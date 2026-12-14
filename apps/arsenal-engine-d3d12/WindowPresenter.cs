using System.Runtime.InteropServices;
using Arsenal.Engine.Lifetime;
using Vortice.Direct3D12;
using Vortice.DXGI;

namespace Arsenal.Engine.Direct3D12;

/// <summary>Flip-model output. A window owns this; simulation does not.</summary>
public sealed class WindowPresenter : IDisposable
{
    readonly GraphicsDevice graphics;
    readonly nint hwnd;
    IDXGISwapChain3? swapchain;
    ID3D12DescriptorHeap? views;
    readonly ID3D12Resource?[] buffers = new ID3D12Resource[GraphicsDevice.FrameCount];
    nint latency;
    bool disposed;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public Format Format { get; private set; } = Format.R16G16B16A16_Float;
    public bool LinearOutput => Format == Format.R16G16B16A16_Float;
    public bool HdrDisplay { get; private set; }
    public float? ReportedPeak { get; private set; }
    public string Display { get; private set; } = "";
    public bool Occluded { get; private set; }
    public long Presents { get; private set; }
    public int ResizeCount { get; private set; }
    public int ImageReadbacks { get; private set; }
    public uint BufferIndex => swapchain!.CurrentBackBufferIndex;
    public ID3D12Resource BackBuffer => buffers[BufferIndex]!;
    public CpuDescriptorHandle RenderTarget => new(views!.GetCPUDescriptorHandleForHeapStart(), (int)BufferIndex,
        graphics.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView));
    public int DescriptorCount => GraphicsDevice.FrameCount;
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(nint handle, uint milliseconds);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);

    public WindowPresenter(GraphicsDevice graphics, nint hwnd, int width, int height, bool forceSdrFormat = false)
    {
        this.graphics = graphics; this.hwnd = hwnd;
        Width = Math.Max(1, width); Height = Math.Max(1, height);
        try {
            if (forceSdrFormat) Format = Format.R8G8B8A8_UNorm;
            CreateSwapChain();
            var space = LinearOutput ? ColorSpaceType.RgbFullG10NoneP709 : ColorSpaceType.RgbFullG22NoneP709;
            var support = swapchain!.CheckColorSpaceSupport(space);
            if ((support & SwapChainColorSpaceSupportFlags.Present) == 0) {
                swapchain.Dispose(); swapchain = null;
                Format = Format.R8G8B8A8_UNorm; CreateSwapChain(); space = ColorSpaceType.RgbFullG22NoneP709;
                support = swapchain!.CheckColorSpaceSupport(space);
                if ((support & SwapChainColorSpaceSupportFlags.Present) == 0) throw new NotSupportedException("No supported swap-chain color space.");
            }
            swapchain.SetColorSpace1(space);
            swapchain.MaximumFrameLatency=2; latency = swapchain.FrameLatencyWaitableObject;
            graphics.Factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAltEnter).CheckError();
            views = graphics.Device.CreateDescriptorHeap(new DescriptorHeapDescription(DescriptorHeapType.RenderTargetView, GraphicsDevice.FrameCount));
            GetBuffers(); RefreshDisplay();
        } catch (Exception error) { Cleanup.Preserve(error, Dispose); throw; }
    }
    void CreateSwapChain()
    {
        var desc = new SwapChainDescription1 { Width=(uint)Width, Height=(uint)Height, Format=Format,
            SampleDescription=new SampleDescription(1,0), BufferUsage=Usage.RenderTargetOutput,
            BufferCount=GraphicsDevice.FrameCount, Scaling=Scaling.Stretch, SwapEffect=SwapEffect.FlipDiscard,
            AlphaMode=AlphaMode.Ignore, Flags=SwapChainFlags.FrameLatencyWaitableObject };
        using var initial = graphics.Factory.CreateSwapChainForHwnd(graphics.Queue, hwnd, desc);
        swapchain = initial.QueryInterface<IDXGISwapChain3>();
    }
    void GetBuffers()
    {
        uint stride=graphics.Device.GetDescriptorHandleIncrementSize(DescriptorHeapType.RenderTargetView);
        for (int i=0;i<buffers.Length;i++) {
            buffers[i]=swapchain!.GetBuffer<ID3D12Resource>((uint)i);
            graphics.Device.CreateRenderTargetView(buffers[i]!, null, new CpuDescriptorHandle(views!.GetCPUDescriptorHandleForHeapStart(),i,stride));
        }
    }
    void ReleaseBuffers()
    {
        var resources=buffers.OfType<IDisposable>().ToArray();Array.Clear(buffers);
        Cleanup.DisposeReverse(resources);
    }
    public void Resize(int width, int height)
    {
        if(width<1||height<1||width==Width&&height==Height)return;
        graphics.WaitIdle(); ReleaseBuffers();
        swapchain!.ResizeBuffers(GraphicsDevice.FrameCount,(uint)width,(uint)height,Format,SwapChainFlags.FrameLatencyWaitableObject).CheckError();
        Width=width;Height=height;GetBuffers();ResizeCount++;RefreshDisplay();
    }
    public void RefreshDisplay()
    {
        // Query the actual containing output, including after moving between monitors.
        HdrDisplay=false;ReportedPeak=null;Display="";
        using var output=swapchain!.GetContainingOutput();
        using var advanced=output.QueryInterfaceOrNull<IDXGIOutput6>();
        if(advanced==null)return;
        var desc=advanced.Description1; Display=desc.DeviceName;
        HdrDisplay=desc.ColorSpace==ColorSpaceType.RgbFullG2084NoneP2020;
        if(float.IsFinite(desc.MaxLuminance)&&desc.MaxLuminance>=80)ReportedPeak=desc.MaxLuminance;
    }
    public bool Ready()
    {
        if(Occluded){var test=swapchain!.Present(0,PresentFlags.Test);test.CheckError();Occluded=test.Code==0x087A0001;if(Occluded)return false;}
        return latency==0||WaitForSingleObject(latency,0)==0;
    }
    public void Begin(ID3D12GraphicsCommandList commands) => commands.ResourceBarrierTransition(BackBuffer,ResourceStates.Present,ResourceStates.RenderTarget);
    public void End(ID3D12GraphicsCommandList commands) => commands.ResourceBarrierTransition(BackBuffer,ResourceStates.RenderTarget,ResourceStates.Present);
    public void Present()
    {
        var result=swapchain!.Present(1,PresentFlags.None); result.CheckError();
        Occluded=result.Code==0x087A0001;Presents++;
    }
    // Record before Present: flip-discard does not retain a presented buffer's contents.
    // Only explicit capture requests allocate or read image memory.
    public OutputCapture RecordCapture(FrameSlot frame)
    {
        var capture=new OutputCapture(graphics,BackBuffer,Width,Height,LinearOutput);
        try {
            frame.Commands.ResourceBarrierTransition(BackBuffer,ResourceStates.Present,ResourceStates.CopySource);
            frame.Commands.CopyTextureRegion(new TextureCopyLocation(capture.Buffer,capture.Footprint),0,0,0,new TextureCopyLocation(BackBuffer,0),null);
            frame.Commands.ResourceBarrierTransition(BackBuffer,ResourceStates.CopySource,ResourceStates.Present);
            ImageReadbacks++;return capture;
        } catch (Exception error) {Cleanup.Preserve(error,capture.Dispose);throw;}
    }
    public void Dispose()
    {
        if(disposed)return;
        graphics.ReleaseResources(this,()=>{
            if(disposed)return;disposed=true;
            Cleanup.Run(ReleaseBuffers,()=>views?.Dispose(),()=>swapchain?.Dispose(),()=>{if(latency!=0)CloseHandle(latency);latency=0;});
        });
    }
}

/// <summary>Owned until its submitted copy retires. Never used for normal rendering.</summary>
public sealed class OutputCapture : IDisposable
{
    readonly GraphicsDevice graphics;
    readonly int width,height;
    readonly bool linear;
    bool disposed;
    internal ID3D12Resource Buffer {get;}
    internal PlacedSubresourceFootPrint Footprint {get;}
    internal OutputCapture(GraphicsDevice graphics,ID3D12Resource source,int width,int height,bool linear)
    {
        this.graphics=graphics;this.width=width;this.height=height;this.linear=linear;
        var fp=new PlacedSubresourceFootPrint[1];
        graphics.Device.GetCopyableFootprints(source.Description,0,1,0,fp,new uint[1],new ulong[1],out ulong bytes);
        Footprint=fp[0];Buffer=graphics.Device.CreateCommittedResource(HeapType.Readback,HeapFlags.None,ResourceDescription.Buffer(bytes),ResourceStates.CopyDest);
    }
    public unsafe float[] Read()
    {
        graphics.WaitIdle();var pixels=new float[width*height*4];byte* mapped=Buffer.Map<byte>(0);
        try {
            for(int y=0;y<height;y++)for(int x=0;x<width*4;x++){
                byte* row=mapped+Footprint.Offset+y*Footprint.Footprint.RowPitch;
                pixels[y*width*4+x]=linear?(float)((Half*)row)[x]:row[x]/255f;
            }
        } finally {Buffer.Unmap(0);}
        return pixels;
    }
    public void Dispose()
    {
        if(disposed)return;
        // A timed-out copy stays rooted by the graphics retirement scope.
        graphics.ReleaseResources(this,()=>{if(disposed)return;disposed=true;Buffer.Dispose();});
    }
}
