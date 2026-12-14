using System.Diagnostics;
using Arsenal.Engine.Lifetime;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Direct3D12.Debug;
using Vortice.DXGI;
using static Vortice.Direct3D12.D3D12;
using static Vortice.DXGI.DXGI;

namespace Arsenal.Engine.Direct3D12;

/// <summary>Single-thread command owner; no window, scene, MIDI or script dependencies.</summary>
public sealed class GraphicsDevice : IDisposable
{
    public const int FrameCount = 3;
    readonly List<IDisposable> owned = [];
    readonly AutoResetEvent completion = new(false);
    readonly Queue<ulong> outstanding = new();
    readonly FrameSlot[] slots = new FrameSlot[FrameCount];
    readonly RetirementScope retirement;
    ulong serial;
    int nextSlot;
    bool disposed, recording;
    public ID3D12Device Device { get; private set; } = null!;
    public ID3D12CommandQueue Queue { get; private set; } = null!;
    public IDXGIFactory4 Factory { get; private set; } = null!;
    public ID3D12Fence Fence { get; private set; } = null!;
    public string Adapter { get; private set; } = "";
    public bool DebugLayer { get; private set; }
    public ulong TimestampFrequency { get; private set; }
    public long SubmittedFrames { get; private set; }
    public int MaxFramesInFlight { get; private set; }
    public int SlotReuseChecks { get; private set; }
    public List<double> GpuMilliseconds { get; } = [];
    public List<string> ValidationMessages { get; } = [];
    public bool CleanupPending => retirement.PendingCount != 0;
    public bool Removed => Device != null && (Device.DeviceRemovedReason.Failure || Fence?.CompletedValue == ulong.MaxValue);
    T Own<T>(T value) where T : IDisposable { owned.Add(value); return value; }

    public GraphicsDevice(bool debug = false)
    {
        retirement = new(WaitForRelease, CheckValidation);
        try {
            if (debug && D3D12GetDebugInterface<ID3D12Debug>(out var layer).Success && layer != null) {
                layer.EnableDebugLayer(); layer.Dispose(); DebugLayer = true;
            }
            Factory = Own(CreateDXGIFactory2<IDXGIFactory4>(false));
            for (uint i = 0; Factory.EnumAdapters1(i, out var adapter).Success; i++) using (adapter) {
                if ((adapter.Description1.Flags & AdapterFlags.Software) != 0) continue;
                if (D3D12CreateDevice(adapter, FeatureLevel.Level_12_0, out ID3D12Device? device).Success && device != null) {
                    Device = Own(device); Adapter = adapter.Description1.Description; break;
                }
            }
            if (Device == null) throw new NotSupportedException("No hardware Direct3D 12 adapter is available.");
            Queue = Own(Device.CreateCommandQueue(CommandListType.Direct));
            Fence = Own(Device.CreateFence(0));
            Queue.GetTimestampFrequency(out ulong frequency).CheckError(); TimestampFrequency = frequency;
            for (int i = 0; i < FrameCount; i++) slots[i] = Own(new FrameSlot(Device, i));
        } catch (Exception error) {
            // This constructor never submits GPU work.
            Cleanup.Preserve(error, () => Cleanup.Run(() => Cleanup.DisposeReverse(owned), completion.Dispose));
            throw;
        }
    }

    public bool Ready {
        get {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (retirement.Quiescing) return false;
            ThrowIfRemoved();
            while (outstanding.TryPeek(out ulong value) && Fence.CompletedValue >= value) outstanding.Dequeue();
            // At most two unfinished frames, even when Present is not throttling.
            return !recording && outstanding.Count < FrameCount - 1 && Fence.CompletedValue >= slots[nextSlot].FenceValue;
        }
    }

    public FrameSlot BeginFrame()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!Ready) throw new InvalidOperationException("Frame slot is still in use by the GPU.");
        var slot = slots[nextSlot];
        if (slot.FenceValue != 0) {
            SlotReuseChecks++;
            if (GpuMilliseconds.Count == 10000) GpuMilliseconds.RemoveRange(0, 5000);
            GpuMilliseconds.Add(slot.ReadTime(TimestampFrequency));
        }
        slot.Begin(); recording = true; return slot;
    }

    public void Submit(FrameSlot slot)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (retirement.Quiescing) throw new InvalidOperationException("GPU retirement failed; rebuild or close this graphics owner.");
        if (!recording || slot != slots[nextSlot]) throw new InvalidOperationException("Invalid frame owner.");
        slot.End(); Queue.ExecuteCommandList(slot.Commands);
        Queue.Signal(Fence, ++serial).CheckError(); slot.FenceValue = serial;
        outstanding.Enqueue(serial); MaxFramesInFlight = Math.Max(MaxFramesInFlight, outstanding.Count);
        SubmittedFrames++; nextSlot = (nextSlot + 1) % FrameCount; recording = false;
        CheckValidation();
    }

    public void WaitIdle()
    {
        WaitForRetirement(); CheckValidation();
    }

    void WaitForRetirement()
    {
        if (Queue == null || Fence == null) return;
        ThrowIfRemoved();
        // Always fence the queue tail, including Execute succeeding then Signal
        // failing in Submit. The frame-slot bookkeeping cannot prove retirement.
        ulong target = ++serial;
        Queue.Signal(Fence, target).CheckError();
        if (Fence.CompletedValue < target) {
            Fence.SetEventOnCompletion(target, completion).CheckError();
            var wait = Stopwatch.StartNew();
            while (Fence.CompletedValue < target) {
                ThrowIfRemoved();
                int remaining = 5000 - (int)wait.ElapsedMilliseconds;
                if (remaining <= 0 || !completion.WaitOne(remaining)) {
                    ThrowIfRemoved(); throw new TimeoutException("GPU did not retire commands within five seconds.");
                }
                // A prior timed-out wait can signal this same event later. The
                // actual completed value, not the event alone, is the proof.
            }
        }
        ThrowIfRemoved(); outstanding.Clear();
    }

    void WaitForRelease()
    {
        if (Removed) return;
        try { WaitForRetirement(); }
        catch (Exception) when (Removed) { /* Removed devices cannot keep executing. */ }
    }

    public void ReleaseResources(object owner, Action release) => retirement.Release(owner, release);

    public void ThrowIfRemoved()
    {
        if (Removed || Fence?.CompletedValue == ulong.MaxValue) throw new GraphicsDeviceLostException($"Direct3D device removed: {Device.DeviceRemovedReason}");
    }

    public void CheckValidation()
    {
        if (!DebugLayer || Device == null) return;
        using var info = Device.QueryInterface<ID3D12InfoQueue>();
        string? error = null;
        for (ulong i = 0; i < info.NumStoredMessages; i++) {
            var message = info.GetMessage(i); string text = $"{message.Severity}: {message.Description}";
            if (ValidationMessages.Count < 200 && !ValidationMessages.Contains(text)) ValidationMessages.Add(text);
            if (message.Severity is MessageSeverity.Error or MessageSeverity.Corruption) error ??= text;
        }
        info.ClearStoredMessages();
        if (error != null) throw new InvalidOperationException(error);
    }

    public void Dispose()
    {
        if (disposed) return;
        ReleaseResources(this, () => {
            disposed = true; recording = false;
            var resources = owned.ToArray(); owned.Clear();
            Cleanup.Run(() => Cleanup.DisposeReverse(resources), completion.Dispose);
        });
    }
}

public sealed class GraphicsDeviceLostException(string message) : Exception(message);

public sealed unsafe class FrameSlot : IDisposable
{
    readonly List<IDisposable> owned = [];
    bool mapped, disposed;
    public const int UploadCapacity = 1024 * 1024;
    public int Index { get; }
    public ulong FenceValue { get; internal set; }
    public ID3D12CommandAllocator Allocator { get; }
    public ID3D12GraphicsCommandList Commands { get; }
    public ID3D12Resource UploadBuffer { get; }
    readonly ID3D12QueryHeap queries;
    readonly ID3D12Resource timestamps;
    readonly byte* upload;
    int offset;
    public int UploadedBytes => offset;
    internal FrameSlot(ID3D12Device device, int index)
    {
        T Own<T>(T value) where T : IDisposable { owned.Add(value); return value; }
        Index = index;
        try {
            Allocator = Own(device.CreateCommandAllocator(CommandListType.Direct));
            Commands = Own(device.CreateCommandList<ID3D12GraphicsCommandList>(CommandListType.Direct, Allocator)); Commands.Close();
            UploadBuffer = Own(device.CreateCommittedResource(HeapType.Upload, HeapFlags.None, ResourceDescription.Buffer(UploadCapacity), ResourceStates.GenericRead));
            upload = UploadBuffer.Map<byte>(0); mapped = true;
            queries = Own(device.CreateQueryHeap<ID3D12QueryHeap>(new QueryHeapDescription(QueryHeapType.Timestamp, 2)));
            timestamps = Own(device.CreateCommittedResource(HeapType.Readback, HeapFlags.None, ResourceDescription.Buffer(16), ResourceStates.CopyDest));
        } catch (Exception error) { Cleanup.Preserve(error, Dispose); throw; }
    }
    internal void Begin() { offset = 0; Allocator.Reset(); Commands.Reset(Allocator); Commands.EndQuery(queries, QueryType.Timestamp, 0); }
    public ulong Upload(ReadOnlySpan<float> values)
    {
        int aligned = (offset + 255) & ~255, bytes = checked(values.Length * sizeof(float));
        if (bytes > UploadCapacity - aligned) throw new InvalidOperationException("Per-frame upload budget exceeded.");
        values.CopyTo(new Span<float>(upload + aligned, values.Length)); offset = aligned + bytes; return (ulong)aligned;
    }
    internal void End() { Commands.EndQuery(queries, QueryType.Timestamp, 1); Commands.ResolveQueryData(queries, QueryType.Timestamp, 0, 2, timestamps, 0); Commands.Close(); }
    internal double ReadTime(ulong frequency) { ulong* p = timestamps.Map<ulong>(0); double ms = (p[1] - p[0]) * 1000.0 / frequency; timestamps.Unmap(0); return ms; }
    public void Dispose()
    {
        if (disposed) return; disposed = true;
        var resources = owned.ToArray(); owned.Clear();
        Cleanup.Run(() => { if (mapped) { mapped = false; UploadBuffer.Unmap(0); } }, () => Cleanup.DisposeReverse(resources));
    }
}
