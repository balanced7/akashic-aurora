using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Arsenal.Engine.Lifetime;
using Arsenal.Piano.Core;

namespace Arsenal.Piano.Platform;

public sealed class WindowsMidi : IDisposable
{
    public record Device(int Id, string Name, string Identity = "")
    {
        public MidiEndpoint Endpoint => new(Id, Name, Identity);
        public override string ToString() => Name;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct InCaps { public ushort Manufacturer, Product; public uint Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public uint Support; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OutCaps { public ushort Manufacturer, Product; public uint Version; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public ushort Technology, Voices, Notes, ChannelMask; public uint Support; }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    delegate void MidiCallback(nint handle, uint message, nuint instance, nuint data, nuint milliseconds);
    [DllImport("winmm.dll")] static extern uint midiInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint midiInGetDevCapsW(nuint device, out InCaps caps, uint size);
    [DllImport("winmm.dll")] static extern uint midiInOpen(out nint handle, uint device, MidiCallback callback, nuint instance, uint flags);
    [DllImport("winmm.dll")] static extern uint midiInStart(nint handle);
    [DllImport("winmm.dll")] static extern uint midiInStop(nint handle);
    [DllImport("winmm.dll")] static extern uint midiInClose(nint handle);
    [DllImport("winmm.dll")] static extern uint midiOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint midiOutGetDevCapsW(nuint device, out OutCaps caps, uint size);
    [DllImport("winmm.dll")] static extern uint midiOutOpen(out nint handle, uint device, nint callback, nuint instance, uint flags);
    [DllImport("winmm.dll")] static extern uint midiOutShortMsg(nint handle, uint message);
    [DllImport("winmm.dll")] static extern uint midiOutReset(nint handle);
    [DllImport("winmm.dll")] static extern uint midiOutClose(nint handle);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint midiInGetErrorTextW(uint error, StringBuilder text, uint size);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern uint midiOutGetErrorTextW(uint error, StringBuilder text, uint size);

    internal sealed class InputDriver(Action<string>? trace=null) : IMidiInputDriver
    {
        public long Opens, Starts, Stops, Closes;
        public MidiDriverCounts Counts=>new(Opens,Starts,Stops,Closes);
        public void Call(string operation,Func<uint> call)
        {
            trace?.Invoke("native begin "+operation);
            uint result=call();trace?.Invoke($"native end {operation}; result={result}");
            Check(result,operation);
        }
        public IMidiInputPort Open(MidiEndpoint device, Action<int, double> receive) => new InputPort(this, device, receive);
    }
    sealed class InputPort : IMidiInputPort
    {
        // The OS holds a function pointer, not a GC root. Never collect a failed-close callback.
        static readonly HashSet<InputPort> live = [];
        static readonly object ownership = new();
        readonly InputDriver driver;
        readonly MidiCallback callback;
        nint handle;
        double startedAt;
        public InputPort(InputDriver driver, MidiEndpoint device, Action<int, double> receive)
        {
            this.driver = driver;
            callback = (_, message, _, data, milliseconds) => {
                if (message is not (0x3C3 or 0x3CC)) return;
                // No WinMM calls, locks, UI or rendering in the callback. Timestamp is
                // relative to Start, not delivery, so delayed pre-resume data drops.
                receive(unchecked((int)data), MidiTimestampClock.FromMilliseconds(unchecked((uint)milliseconds), Volatile.Read(ref startedAt), Now));
            };
            driver.Opens++;
            driver.Call("open input "+device.Identity,()=>midiInOpen(out handle, (uint)device.Id, callback, 0, 0x30000 | 0x20));
            lock (ownership) live.Add(this);
        }
        public void Start()
        {
            Volatile.Write(ref startedAt, Now);
            driver.Starts++;
            driver.Call("start input",()=>midiInStart(handle));
        }
        public void Dispose()
        {
            if (handle == 0) return;
            // Short-message-only input: no prepared/queued SysEx buffers to reset/unprepare.
            // Stop may fail after unplug; still attempt Close. Retain the root on close failure.
            Cleanup.Run(
                () => { driver.Stops++; driver.Call("stop input",()=>midiInStop(handle)); },
                () => {
                    driver.Closes++; driver.Call("close input",()=>midiInClose(handle));
                    handle = 0;
                    lock (ownership) live.Remove(this);
                    GC.KeepAlive(callback);
                });
        }
    }

    readonly InputDriver driver = new();
    readonly IMidiInputSession input;
    readonly MidiBrokerInput? broker;
    readonly MidiOutputNotes forwarded = new();
    nint output;
    MidiEndpoint? outputDevice;
    bool outputNeedsReconnect, disposed;
    public WindowsMidi(bool persistent=false)
    {
        if(persistent)input=broker=new MidiBrokerInput(MidiHostEndpoint.Current());
        else input=new MidiInputSession(driver,()=>Now);
    }
    public List<Device> EnumerateInputs()=>broker==null?Inputs():
        new[]{new Device(-1,"None — computer keys / demo")}.Concat(broker.Catalog().Select(d=>new Device(d.Id,d.Name,d.Identity))).ToList();
    public List<Device> EnumerateOutputs()=>broker==null?Outputs():[new(-1,"None — FL Studio handles sound")];
    public MidiQueue Queue => input.Queue;
    public int Generation => input.Generation;
    public bool InputConnected => input.Listening;
    public MidiEndpoint? RetainedInput => input.Retained;
    public MidiEndpoint? RetainedOutput => outputDevice;
    public bool OutputNeedsReconnect => outputNeedsReconnect;
    public string? OutputReleaseError { get; private set; }
    public string InputName => input.Listening ? input.Retained!.Name : "None";
    public string InputStatus => broker?.Status ?? (input.Listening ? $"Listening · {InputName}" : input.Retained == null ? "Disconnected" :
        input.NeedsReconnect ? "Device changed or release pending · reconnect or release" : $"Disconnected · {input.Retained.Name} kept ready");
    public long Received => input.Received;
    public long NoteOnsReceived => input.NoteOnsReceived;
    public object InputDriverCalls => broker?.DriverCalls??driver.Counts;
    public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    static string Identity(ushort manufacturer, ushort product, uint version, string name) => $"{manufacturer:X4}:{product:X4}:{version:X8}:{name}";
    public static List<Device> Inputs()
    {
        var result = new List<Device> { new(-1, "None — computer keys / demo") };
        for (uint i = 0; i < midiInGetNumDevs(); i++)
            if (midiInGetDevCapsW(i, out var c, (uint)Marshal.SizeOf<InCaps>()) == 0)
                result.Add(new((int)i, c.Name, Identity(c.Manufacturer, c.Product, c.Version, c.Name)));
        return result;
    }
    public static List<Device> Outputs()
    {
        var result = new List<Device> { new(-1, "None — visualizer only") };
        for (uint i = 0; i < midiOutGetNumDevs(); i++)
            if (midiOutGetDevCapsW(i, out var c, (uint)Marshal.SizeOf<OutCaps>()) == 0)
                result.Add(new((int)i, c.Name, Identity(c.Manufacturer, c.Product, c.Version, c.Name)));
        return result;
    }
    static void Check(uint error, string operation, bool isOutput = false)
    {
        if (error == 0) return;
        var text = new StringBuilder(256);
        if (isOutput) midiOutGetErrorTextW(error, text, 256); else midiInGetErrorTextW(error, text, 256);
        throw new IOException($"MIDI {operation} ({error}): {text}");
    }
    public void OpenInput(Device device) => input.Connect(device.Endpoint);
    public void ResumeInput(Device device){if(broker!=null)broker.Resume(device.Endpoint);else input.Connect(device.Endpoint);}
    public void StopInputHost(){if(broker==null)throw new IOException("Persistent MIDI mode is not enabled.");broker.StopHost();}
    public void RetryInputHost(){if(broker==null)throw new IOException("Persistent MIDI mode is not enabled.");broker.RetryAttach();}
    public void DisconnectInput() => input.Pause();
    public void ReleaseInput() => input.Release();
    public void ObserveInputs(IEnumerable<Device> devices) => input.ObserveCatalog(devices.Select(d => d.Endpoint));
    public void ObserveOutputs(IEnumerable<Device> devices)
    {
        if (outputDevice == null) return;
        var found = MidiEndpoint.Unique(devices.Select(d => d.Endpoint), outputDevice.Identity);
        if (found == null) outputNeedsReconnect = true;
        else outputDevice = found; // Never clear invalidation without explicit reconnect.
    }
    public void OpenOutput(Device device)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if(broker!=null&&device.Id>=0)throw new IOException("Persistent MIDI mode uses input only; FL Studio handles sound.");
        if (output != 0 && !outputNeedsReconnect && outputDevice == device.Endpoint) return;
        CloseOutput();
        if (device.Id < 0) return;
        Check(midiOutOpen(out output, (uint)device.Id, 0, 0, 0), "open output", true);
        outputDevice = device.Endpoint; outputNeedsReconnect = false; OutputReleaseError = null;
    }
    public void Send(int data)
    {
        if (output == 0 || outputNeedsReconnect) return;
        SendOutput(data);
    }
    void SendOutput(int data)
    {
        Check(midiOutShortMsg(output, unchecked((uint)data)), "send output", true);
        forwarded.Observe(data);
    }
    public void ReleaseForwardedNotes()
    {
        if (output == 0) return;
        try {
            forwarded.Release(data => Check(midiOutShortMsg(output, unchecked((uint)data)), "release output", true));
            OutputReleaseError = null;
        } catch (Exception error) { OutputReleaseError = error.Message; throw; }
    }
    // Reserved for explicit panic, never an input connection transition.
    public void Silence()
    {
        if (output == 0 || outputNeedsReconnect) return;
        forwarded.EmergencyReset(
            data => Check(midiOutShortMsg(output, unchecked((uint)data)), "silence output", true),
            () => { Check(midiOutReset(output), "reset output", true); OutputReleaseError = null; });
    }
    void CloseOutput()
    {
        if (output == 0) return;
        outputNeedsReconnect = true;
        Cleanup.Run(ReleaseForwardedNotes, () => {
            Check(midiOutClose(output), "close output", true);
            output = 0; outputDevice = null; forwarded.Clear(); outputNeedsReconnect = false;
        });
    }
    public void Dispose() { disposed = true; Cleanup.Run(input.Dispose, CloseOutput); }
}
