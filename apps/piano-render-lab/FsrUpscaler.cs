using System.Runtime.InteropServices;
using Vortice.Direct3D12;

namespace Arsenal.Piano.RenderLab;

// ABI for the public FidelityFX SDK 2.4.0 / upscaler API 4.1.2.
// The caller owns the D3D12 queue, resources, barriers, and fence completion.
// No graphics API sharing, window, MIDI device, or application settings are used.
internal sealed unsafe class FsrUpscaler : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Header { public ulong Type; public nint Next; }
    [StructLayout(LayoutKind.Sequential)] struct Backend { public Header Header; public nint Device; }
    [StructLayout(LayoutKind.Sequential)]
    struct CreateDesc
    {
        public Header Header; public uint Flags, Width, Height, OutputWidth, OutputHeight; public nint Message;
    }
    [StructLayout(LayoutKind.Sequential)] struct VersionDesc { public Header Header; public ulong Id; public nint Name; }
    [StructLayout(LayoutKind.Sequential)]
    internal struct Resource
    {
        public nint Pointer;
        public uint Type, Format, Width, Height, Depth, Mips, Flags, Usage, State;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct DispatchDesc
    {
        public Header Header; public nint CommandList;
        public Resource Color, Depth, Motion, Exposure, Reactive, Composition, Output;
        public float JitterX, JitterY, MotionScaleX, MotionScaleY;
        public uint Width, Height, OutputWidth, OutputHeight;
        public byte Sharpen; public float Sharpness, DeltaMs, PreExposure; public byte Reset;
        public float Near, Far, Fov, ToMeters; public uint Flags;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint CreateContext(nint* context, CreateDesc* desc, nint allocator);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint DestroyContext(nint* context, nint allocator);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Query(nint* context, VersionDesc* desc);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate uint Dispatch(nint* context, DispatchDesc* desc);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Message(uint level, nint text);

    nint library, context;
    Backend* backend;
    CreateDesc* createDesc;
    DestroyContext? destroy;
    Dispatch? dispatch;
    readonly Message callback;
    readonly List<string> messages = [];
    public string Provider { get; private set; } = "";
    public string[] Messages { get { lock (messages) return messages.ToArray(); } }

    public FsrUpscaler(ID3D12Device device, int width, int height, int outputWidth, int outputHeight, string sdkDirectory)
    {
        // C++ bool occupies one byte; the remaining fields retain native alignment.
        if (sizeof(Resource) != 48 || sizeof(DispatchDesc) != 432 || sizeof(CreateDesc) != 48)
            throw new PlatformNotSupportedException("Unexpected FidelityFX ABI layout; x64 is required.");
        callback = (level, text) => { lock (messages) messages.Add($"{level}: {Marshal.PtrToStringUni(text)}"); };
        try
        {
            library = NativeLibrary.Load(Path.Combine(Path.GetFullPath(sdkDirectory), "amd_fidelityfx_loader_dx12.dll"));
            destroy = Api<DestroyContext>("ffxDestroyContext");
            dispatch = Api<Dispatch>("ffxDispatch");
            // The API requires descriptor chains to remain alive for the context lifetime.
            backend = (Backend*)NativeMemory.AllocZeroed((nuint)sizeof(Backend));
            *backend = new() { Header = new() { Type = 2 }, Device = device.NativePointer };
            createDesc = (CreateDesc*)NativeMemory.AllocZeroed((nuint)sizeof(CreateDesc));
            *createDesc = new()
            {
                Header = new() { Type = 0x10000, Next = (nint)backend },
                Flags = 1 | 32 | 128,
                Width = (uint)width,
                Height = (uint)height,
                OutputWidth = (uint)outputWidth,
                OutputHeight = (uint)outputHeight,
                Message = Marshal.GetFunctionPointerForDelegate(callback)
            };
            fixed (nint* c = &context) Check(Api<CreateContext>("ffxCreateContext")(c, createDesc, 0), "create");
            VersionDesc version = new() { Header = new() { Type = 6 } };
            fixed (nint* c = &context) Check(Api<Query>("ffxQuery")(c, &version), "version query");
            Provider = Marshal.PtrToStringAnsi(version.Name) ?? "unknown";
        }
        catch { Dispose(); throw; }
    }

    T Api<T>(string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

    public static Resource Describe(ID3D12Resource resource, uint format, uint usage, uint state) => new()
    {
        Pointer = resource.NativePointer,
        Type = 2,
        Format = format,
        Width = (uint)resource.Description.Width,
        Height = resource.Description.Height,
        Depth = 1,
        Mips = 1,
        Usage = usage,
        State = state
    };

    public void Record(ID3D12GraphicsCommandList commands, Resource color, Resource depth, Resource motion,
        Resource reactive, Resource composition, Resource output, bool reset, float jitterX = 0, float jitterY = 0)
    {
        ObjectDisposedException.ThrowIf(context == 0, this);
        DispatchDesc desc = new()
        {
            Header = new() { Type = 0x10001 },
            CommandList = commands.NativePointer,
            Color = color,
            Depth = depth,
            Motion = motion,
            Reactive = reactive,
            Composition = composition,
            Output = output,
            JitterX = jitterX,
            JitterY = jitterY,
            MotionScaleX = color.Width,
            MotionScaleY = color.Height,
            Width = color.Width,
            Height = color.Height,
            OutputWidth = output.Width,
            OutputHeight = output.Height,
            DeltaMs = 1000f / 60,
            PreExposure = 1,
            Reset = (byte)(reset ? 1 : 0),
            Near = .1f,
            Far = 1000,
            Fov = MathF.PI / 3,
            ToMeters = 1
        };
        fixed (nint* c = &context) Check(dispatch!(c, &desc), "dispatch");
    }

    static void Check(uint result, string operation)
    {
        if (result != 0) throw new InvalidOperationException($"FidelityFX {operation} failed: {result}");
    }
    public void Dispose()
    {
        try { fixed (nint* c = &context) if (context != 0) Check(destroy!(c, 0), "destroy"); }
        finally
        {
            context = 0; NativeMemory.Free(createDesc); createDesc = null; NativeMemory.Free(backend); backend = null;
            if (library != 0) { NativeLibrary.Free(library); library = 0; }
        }
        GC.KeepAlive(callback);
    }
}
