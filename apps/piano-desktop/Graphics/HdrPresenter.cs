using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using static Vortice.Direct3D11.D3D11;
using static Vortice.DXGI.DXGI;
namespace Arsenal.Piano.Graphics;

// The D3D child HWND is separate from the GLControl's WGL HWND. Only the shared
// offscreen texture crosses APIs; no swapchain buffer is registered with WGL.
public sealed class HdrPresenter : IDisposable
{
    [DllImport("opengl32.dll", CharSet=CharSet.Ansi)] static extern nint wglGetProcAddress(string name);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate nint OpenDevice(nint device);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate bool CloseDevice(nint device);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate nint RegisterObject(nint device,nint resource,uint name,uint type,uint access);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate bool UnregisterObject(nint device,nint resource);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate bool LockObjects(nint device,int count,ref nint resource);
    static T Entry<T>(string name) where T:Delegate {nint p=wglGetProcAddress(name);if(p==0||p==1||p==2||p==3||p==-1)throw new NotSupportedException(name+" unavailable");return Marshal.GetDelegateForFunctionPointer<T>(p);}
    readonly OpenDevice open=Entry<OpenDevice>("wglDXOpenDeviceNV");
    readonly CloseDevice close=Entry<CloseDevice>("wglDXCloseDeviceNV");
    readonly RegisterObject register=Entry<RegisterObject>("wglDXRegisterObjectNV");
    readonly UnregisterObject unregister=Entry<UnregisterObject>("wglDXUnregisterObjectNV");
    readonly LockObjects acquire=Entry<LockObjects>("wglDXLockObjectsNV"),release=Entry<LockObjects>("wglDXUnlockObjectsNV");
    ID3D11Device? device;ID3D11DeviceContext? context;IDXGIFactory2? factory;IDXGISwapChain3? swapchain;ID3D11Texture2D? shared;
    nint interop,registration;int texture,fbo;bool locked;
    string? testFailure;
    public void ScheduleTestFailure(string stage)=>testFailure=stage;
    void TestFailure(string stage){if(testFailure==stage){testFailure=null;throw new InvalidOperationException("Simulated DXGI failure at "+stage);}}
    public int Width {get;private set;}public int Height {get;private set;}
    public int CapacityWidth {get;private set;}public int CapacityHeight {get;private set;}
    public bool HdrEnabled {get;private set;}public float PeakNits {get;private set;}=1000;
    public bool PeakReported {get;private set;}public float MinNits {get;private set;}public float FullFrameNits {get;private set;}
    public float SdrWhiteNits {get;private set;}=80;
    public string Display {get;private set;}="";public string Adapter {get;private set;}="";
    public string OutputColorSpace {get;private set;}="";
    public HdrPresenter(nint hwnd,int width,int height)
    {
        try {
            D3D11CreateDevice(nint.Zero,DriverType.Hardware,DeviceCreationFlags.BgraSupport,
                [FeatureLevel.Level_11_1,FeatureLevel.Level_11_0],out device,out _,out context).CheckError();
            using var dxgi=device.QueryInterface<IDXGIDevice>();using var adapter=dxgi.GetAdapter();Adapter=adapter.Description.Description;
            factory=adapter.GetParent<IDXGIFactory2>();interop=open(device.NativePointer);
            if(interop==0)throw new NotSupportedException("GPU does not support OpenGL/D3D11 sharing on the selected adapter");
            // Registration churn retains allocations on some WGL interop drivers.
            // Reserve the attached displays once; resizing only changes the viewport
            // and swapchain. Unusually large windows grow this allocation in blocks.
            Width=width;Height=height;
            int reserveWidth=Math.Max(width,Screen.AllScreens.Max(s=>s.Bounds.Width));
            int reserveHeight=Math.Max(height,Screen.AllScreens.Max(s=>s.Bounds.Height));
            ResizeShared(reserveWidth,reserveHeight);
            if(hwnd!=0){
                var desc=new SwapChainDescription1{Width=(uint)width,Height=(uint)height,Format=Format.R16G16B16A16_Float,
                    SampleDescription=new SampleDescription(1,0),BufferUsage=Usage.RenderTargetOutput,BufferCount=2,
                    Scaling=Scaling.Stretch,SwapEffect=SwapEffect.FlipDiscard,AlphaMode=AlphaMode.Ignore};
                using var initial=factory.CreateSwapChainForHwnd(device,hwnd,desc);
                swapchain=initial.QueryInterface<IDXGISwapChain3>();
                swapchain.SetColorSpace1(ColorSpaceType.RgbFullG10NoneP709);
                factory.MakeWindowAssociation(hwnd,WindowAssociationFlags.IgnoreAltEnter);
                RefreshDisplay();
            }
        } catch {try{Dispose();}catch{}throw;}
    }
    void ResizeShared(int width,int height)
    {
        ClearShared();CapacityWidth=width;CapacityHeight=height;
        shared=device!.CreateTexture2D(new Texture2DDescription{Width=(uint)width,Height=(uint)height,MipLevels=1,ArraySize=1,
            Format=Format.R16G16B16A16_Float,SampleDescription=new SampleDescription(1,0),Usage=ResourceUsage.Default,
            BindFlags=BindFlags.RenderTarget|BindFlags.ShaderResource});
        texture=GL.GenTexture();registration=register(interop,shared.NativePointer,(uint)texture,(uint)TextureTarget.Texture2D,1);
        if(registration==0)throw new NotSupportedException("RGBA16F GPU sharing failed ("+Marshal.GetLastWin32Error()+")");
        if(!acquire(interop,1,ref registration))throw new InvalidOperationException("GPU interop lock failed");locked=true;
        fbo=GL.GenFramebuffer();GL.BindFramebuffer(FramebufferTarget.Framebuffer,fbo);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,TextureTarget.Texture2D,texture,0);
        if(GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer)!=FramebufferErrorCode.FramebufferComplete)throw new InvalidOperationException("Shared HDR framebuffer incomplete");
        Unlock();
    }
    public void Resize(int width,int height){
        TestFailure("Resize");if(width==Width&&height==Height)return;
        if(width>CapacityWidth||height>CapacityHeight)
            ResizeShared(Math.Max(CapacityWidth,(width+511)/512*512),Math.Max(CapacityHeight,(height+511)/512*512));
        swapchain?.ResizeBuffers(2,(uint)width,(uint)height,Format.R16G16B16A16_Float,SwapChainFlags.None).CheckError();
        Width=width;Height=height;
    }
    public void RefreshDisplay(){
        if(swapchain==null)return;
        if(!factory!.IsCurrent){factory.Dispose();factory=CreateDXGIFactory1<IDXGIFactory2>();}
        using var containing=swapchain.GetContainingOutput();nint monitor=containing.Description.Monitor;
        for(uint i=0;factory.EnumAdapters1(i,out var adapter).Success;i++)using(adapter){
            for(uint j=0;adapter.EnumOutputs(j,out var output).Success;j++)using(output){
                if(output.Description.Monitor!=monitor)continue;
                using var advanced=output.QueryInterface<IDXGIOutput6>();var d=advanced.Description1;
                Display=d.DeviceName;OutputColorSpace=d.ColorSpace.ToString();HdrEnabled=d.ColorSpace==ColorSpaceType.RgbFullG2084NoneP2020;
                PeakReported=float.IsFinite(d.MaxLuminance)&&d.MaxLuminance>=80;PeakNits=PeakReported?d.MaxLuminance:1000;MinNits=d.MinLuminance;FullFrameNits=d.MaxFullFrameLuminance;SdrWhiteNits=HdrEnabled?Platform.DisplayColor.SdrWhiteNits(Display):80;return;
            }
        }
        HdrEnabled=false;PeakReported=false;PeakNits=1000;MinNits=FullFrameNits=0;SdrWhiteNits=80;
    }
    public void Bind(){if(!acquire(interop,1,ref registration))throw new InvalidOperationException("GPU interop lock failed");locked=true;GL.BindFramebuffer(FramebufferTarget.Framebuffer,fbo);GL.Viewport(0,0,Width,Height);TestFailure("Bind");}
    void Unlock(){GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);if(locked){if(!release(interop,1,ref registration))throw new InvalidOperationException("GPU interop unlock failed");locked=false;}}
    public void Present(){TestFailure("Present");Unlock();if(swapchain==null)return;using var back=swapchain.GetBuffer<ID3D11Texture2D>(0);context!.CopySubresourceRegion(back,0,0,0,0,shared!,0,new Vortice.Mathematics.Box(0,0,0,Width,Height,1));swapchain.Present(1,PresentFlags.None).CheckError();}
    public float[] Probe(){ProbeValues(-.125f,1.5f,4f);ProbeValues(0,0,0);return ProbeValues(.25f,1f,4f);}
    unsafe float[] ProbeValues(float red,float green,float blue)
    {
        Bind();GL.ClearColor(red,green,blue,1f);GL.Clear(ClearBufferMask.ColorBufferBit);Unlock();
        var desc=shared!.Description;desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CPUAccessFlags=CpuAccessFlags.Read;
        using var staging=device!.CreateTexture2D(desc);context!.CopyResource(staging,shared);
        var map=context.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        try {var p=(Half*)map.DataPointer;float[] values=[(float)p[0],(float)p[1],(float)p[2],(float)p[3]];
            if(Math.Abs(values[0]-red)>.001f||Math.Abs(values[1]-green)>.001f||Math.Abs(values[2]-blue)>.001f)throw new InvalidOperationException("HDR GPU handoff roundtrip corrupted: "+string.Join(",",values));return values;
        } finally {context.Unmap(staging,0);}
    }
    public object Diagnostics()=>new{adapter=Adapter,width=Width,height=Height,capacityWidth=CapacityWidth,capacityHeight=CapacityHeight,display=Display,hdrEnabled=HdrEnabled,peakNits=PeakNits,peakReported=PeakReported,minNits=MinNits,fullFrameNits=FullFrameNits,signedScRgbProbe=true,sdrWhiteNits=SdrWhiteNits,outputColorSpace=OutputColorSpace,swapchain="R16G16B16A16_FLOAT / scRGB linear / flip discard",gpuSharing="WGL_NV_DX_interop2"};
    public unsafe object InspectOutput(){
        if(locked)throw new InvalidOperationException("Readback while owned by GL");
        var desc=shared!.Description;desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CPUAccessFlags=CpuAccessFlags.Read;
        using var staging=device!.CreateTexture2D(desc);context!.CopyResource(staging,shared);var map=context.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        try{float max=0,min=0,maxLuminance=0;int aboveWhite=0,bad=0,negative=0,black=0;
            for(int y=0;y<Height;y++){var p=(Half*)((byte*)map.DataPointer+y*map.RowPitch);for(int x=0;x<Width;x++){
                float r=(float)p[x*4],g=(float)p[x*4+1],b=(float)p[x*4+2];
                if(r==0&&g==0&&b==0)black++;
                maxLuminance=Math.Max(maxLuminance,(r*.2126f+g*.7152f+b*.0722f)*80);
                for(int c=0;c<3;c++){float v=(float)p[x*4+c];if(!float.IsFinite(v))bad++;else{max=Math.Max(max,v);min=Math.Min(min,v);if(v>1)aboveWhite++;if(v<0)negative++;}}
            }}
            if(bad>0)throw new InvalidOperationException("Nonfinite scRGB output");return new{format="RGBA16F linear scRGB",maxScRgb=max,minScRgb=min,maxLuminanceNits=maxLuminance,componentsAbove80Nits=aboveWhite,negativeWideGamutComponents=negative,blackPixels=black,nonFinite=bad};
        }finally{context.Unmap(staging,0);}
    }
    public unsafe Bitmap CaptureSdrForValidation(){
        var desc=shared!.Description;desc.Usage=ResourceUsage.Staging;desc.BindFlags=BindFlags.None;desc.CPUAccessFlags=CpuAccessFlags.Read;
        using var staging=device!.CreateTexture2D(desc);context!.CopyResource(staging,shared);var map=context.Map(staging,0,MapMode.Read,Vortice.Direct3D11.MapFlags.None);
        var image=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var bits=image.LockBits(new Rectangle(0,0,Width,Height),System.Drawing.Imaging.ImageLockMode.WriteOnly,image.PixelFormat);
        byte Encode(float x){x=Math.Max(0,x*80/SdrWhiteNits);float v=x<=.0031308f?12.92f*x:1.055f*MathF.Pow(x,1/2.4f)-.055f;return (byte)Math.Clamp((int)MathF.Round(v*255),0,255);}
        try{for(int y=0;y<Height;y++){var src=(Half*)((byte*)map.DataPointer+y*map.RowPitch);byte* dest=(byte*)bits.Scan0+y*bits.Stride;for(int x=0;x<Width;x++){dest[x*4]=Encode((float)src[x*4+2]);dest[x*4+1]=Encode((float)src[x*4+1]);dest[x*4+2]=Encode((float)src[x*4]);dest[x*4+3]=255;}}}
        finally{image.UnlockBits(bits);context.Unmap(staging,0);}return image;
    }
    void ClearShared(){if(locked)Unlock();if(registration!=0){if(!unregister(interop,registration))throw new InvalidOperationException("GPU interop unregister failed");registration=0;}if(fbo!=0){GL.DeleteFramebuffer(fbo);fbo=0;}if(texture!=0){GL.DeleteTexture(texture);texture=0;}shared?.Dispose();shared=null;}
    public void Dispose(){
        Exception? failure=null;void Attempt(Action action){try{action();}catch(Exception e){failure??=e;}}
        if(locked)Attempt(Unlock);locked=false;
        if(registration!=0)Attempt(()=>{if(!unregister(interop,registration))throw new InvalidOperationException("GPU unregister failed during disposal");});registration=0;
        if(fbo!=0)Attempt(()=>GL.DeleteFramebuffer(fbo));fbo=0;
        if(texture!=0)Attempt(()=>GL.DeleteTexture(texture));texture=0;
        Attempt(()=>shared?.Dispose());shared=null;Attempt(()=>swapchain?.Dispose());swapchain=null;
        if(interop!=0)Attempt(()=>close(interop));interop=0;
        Attempt(()=>factory?.Dispose());factory=null;Attempt(()=>context?.Dispose());context=null;Attempt(()=>device?.Dispose());device=null;
        if(failure!=null)throw new InvalidOperationException("Presentation resources released with a driver error",failure);
    }
}
