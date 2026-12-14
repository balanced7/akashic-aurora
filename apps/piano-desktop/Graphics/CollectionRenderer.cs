using System.Drawing.Imaging;
using PixelFormat=OpenTK.Graphics.OpenGL4.PixelFormat;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Arsenal.Piano.Core;
namespace Arsenal.Piano.Graphics;

public sealed partial class CollectionRenderer : IDisposable
{
    CollectionScene scene=new();Shader post=new("fullscreen.vert","post.frag");readonly int vao=GL.GenVertexArray();
    CollectionScene? previousScene;Shader? previousPost;string previousRevision="embedded";
    public string VisualRevision {get;private set;}="embedded";
    RenderTarget? msaa,opaque,complete,graded,blur1,blur2,captureTarget;double previous,lastDisplayCheck;
    HdrPresenter? presenter;Settings? currentSettings;string presentationFailure="";
    public int SceneWidth {get;private set;}public int SceneHeight {get;private set;}
    readonly bool sampleShading=Supports("GL_ARB_sample_shading");
    [System.Runtime.InteropServices.DllImport("opengl32.dll",CharSet=System.Runtime.InteropServices.CharSet.Ansi)]static extern nint wglGetProcAddress(string name);
    [System.Runtime.InteropServices.UnmanagedFunctionPointer(System.Runtime.InteropServices.CallingConvention.Winapi)]delegate void MinShading(float value);
    readonly MinShading? minShading;
    readonly GpuTimer gpuTimer=new();
    public object GpuTiming=>gpuTimer.Statistics();
    public void ResetGpuTiming()=>gpuTimer.Reset();
    public void ResetMeasurements()=>gpuTimer.Reset();
    public bool HasPresenter=>presenter!=null;
    public string OutputStatus=>presenter==null?"SDR · OpenGL":presenter.HdrEnabled&&currentSettings?.DisplayMode!="SDR"?"HDR · scRGB":"SDR · scRGB";
    public HdrGrading? Grading=>currentSettings is null?null:HdrGrading.Resolve(currentSettings,presenter?.PeakReported==true?presenter.PeakNits:null);
    public string GradingStatus=>Grading is {} g?$"{g.PaperWhite:0}-nit white · {g.PeakNits:0}-nit peak\n{g.HeadroomStops:0.00} stops for highlights · {(g.UsesReportedPeak?"reported peak":"manual / fallback peak")}":"Waiting for display…";
    public object PresentationDiagnostics=>new{status=OutputStatus,grading=Grading,fallbackReason=presentationFailure,sceneWidth=SceneWidth,sceneHeight=SceneHeight,sampleShading,device=presenter?.Diagnostics()};
    public int Width {get;private set;}public int Height {get;private set;}public int Samples {get;private set;}
    readonly int requestedSamples,highSamples;
    public long Frames {get;private set;}public string Gpu {get;}=GL.GetString(StringName.Renderer);public string Driver {get;}=GL.GetString(StringName.Version);
    public string SourceHash {get;}=System.Text.Json.JsonDocument.Parse(SceneAsset.Text("collection.catalog.json")).RootElement.GetProperty("bundleSha256").GetString()!;public string Chord=>scene.Frame.Chord;public double ScriptMs=>scene.ScriptMs;public int ProgramCount=>scene.ProgramCount;public int MeshCount=>scene.MeshCount;public int TextureCount=>scene.TextureCount;public string Instrument=>scene.Id;
    public CollectionRenderer(){
        var supported=SupportedSamples();requestedSamples=Samples=supported.Max();highSamples=supported.Where(n=>n<=4).Max();
        GL.Enable(EnableCap.Multisample);GL.Enable(EnableCap.ProgramPointSize);if(sampleShading){var p=wglGetProcAddress("glMinSampleShadingARB");if(p!=0)minShading=System.Runtime.InteropServices.Marshal.GetDelegateForFunctionPointer<MinShading>(p);}
    }
    static int[] SupportedSamples(){
        GL.GetInteger(GetPName.MaxSamples,out int max);GL.GetInteger(GetPName.MaxColorTextureSamples,out int textureMax);int limit=Math.Min(8,Math.Min(max,textureMax));
        GL.GetInteger(GetPName.MajorVersion,out int major);GL.GetInteger(GetPName.MinorVersion,out int minor);
        // Global limits do not guarantee that FP16 color and depth both support
        // a sample count. Query the exact attachments before allocating them.
        if(major>4||major==4&&minor>=3||Supports("GL_ARB_internalformat_query2")){
            int[] Counts(ImageTarget target,SizedInternalFormat format){
                GL.GetInternalformat(target,format,InternalFormatParameter.NumSampleCounts,1,out int n);
                if(n is <1 or >64)return [];
                var counts=new int[n];GL.GetInternalformat(target,format,InternalFormatParameter.Samples,n,counts);return counts;
            }
            return Counts(ImageTarget.Texture2DMultisample,SizedInternalFormat.Rgba16f)
                .Intersect(Counts(ImageTarget.Renderbuffer,SizedInternalFormat.DepthComponent24)).Where(n=>n>=1&&n<=limit).Append(1).ToArray();
        }
        return new[]{1,2,4}.Where(n=>n<=Math.Max(1,limit)).ToArray();
    }
    static bool Supports(string extension){GL.GetInteger(GetPName.NumExtensions,out int n);for(int i=0;i<n;i++)if(GL.GetString(StringNameIndexed.Extensions,i)==extension)return true;return false;}
    public void InitializePresentation(nint hwnd,int w,int h){try{presenter=new(hwnd,w,h);presenter.Probe();}catch(Exception e){FallBack(e);}}
    void FallBack(Exception e){var failed=presenter;presenter=null;presentationFailure=e.Message;try{failed?.Dispose();}catch(Exception cleanup){presentationFailure+="; cleanup: "+cleanup.Message;}GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);for(int i=0;i<16&&GL.GetError()!=ErrorCode.NoError;i++){}try{File.WriteAllText(Path.Combine(Program.DataRoot,"presentation-fallback.txt"),e+"\n"+presentationFailure);}catch(IOException){}catch(UnauthorizedAccessException){}}
    public void SimulatePresentationLoss()=>presenter?.ScheduleTestFailure(Program.Option("--failure-stage")??"Present");
    public void ReloadScene(Settings settings,Camera camera){scene.Load(settings.Instrument,settings);camera.Configure(scene.Frame.Views);previous=0;}
    public void RefreshCameraPresets(Camera camera)=>camera.UpdatePresets(scene.Frame.Views);
    public void ReloadVisuals(VisualPackage package,NoteEngine notes,Camera camera,Settings settings,double time,HarmonySnapshot harmony)
    {
        CollectionScene? candidate=null;Shader? candidatePost=null;var oldScene=scene;var oldPost=post;double oldTime=previous;
        try{
            candidate=new(package);candidate.Load(settings.Instrument,settings);candidatePost=new("fullscreen.vert","post.frag",package.Text);
            if(GL.GetUniformLocation(candidatePost.Id,"sceneMs")<0||GL.GetUniformLocation(candidatePost.Id,"resolvedInput")<0)
                throw new InvalidDataException("Visual package needs the coverage-aware resolve shader. Rebuild Live Preview.");
            scene=candidate;post=candidatePost;previous=time;
            // Exercise the real draw path, without presenting the candidate to the HWND.
            Render(notes,camera,settings,time,harmony,false);CheckError();CheckFiniteHdr();CheckFinite(captureTarget!);
            // Exercise both Windows output branches on FP16 storage without presenting.
            Composite(true,captureTarget,false);CheckError();CheckFinite(captureTarget!);
            Composite(true,captureTarget,true);CheckError();CheckFinite(captureTarget!);
        }catch{scene=oldScene;post=oldPost;previous=oldTime;candidate?.Dispose();candidatePost?.Dispose();ResetGpuState();throw;}
        previousScene?.Dispose();previousPost?.Dispose();previousScene=oldScene;previousPost=oldPost;previousRevision=VisualRevision;VisualRevision=package.Revision;
        ResetGpuState();
    }
    public bool RollbackVisuals()
    {
        if(previousScene==null||previousPost==null)return false;
        scene.Dispose();post.Dispose();scene=previousScene;post=previousPost;previousScene=null;previousPost=null;VisualRevision=previousRevision;ResetGpuState();return true;
    }
    void ResetGpuState(){gpuTimer.End();GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.UseProgram(0);GL.BindVertexArray(0);GL.Disable((EnableCap)0x8C36);GL.DepthMask(true);for(int i=0;i<16&&GL.GetError()!=ErrorCode.NoError;i++){} }
    public void Resize(int w,int h,Settings settings){
        if(w<1||h<1)return;double scale=settings.Quality switch{"Ultra"=>1.5,"Reference"=>2,_=>1};
        GL.GetInteger(GetPName.MaxRenderbufferSize,out int max);scale=Math.Min(scale,(double)max/Math.Max(w,h));
        int sw=Math.Max(w,(int)Math.Round(w*scale)),sh=Math.Max(h,(int)Math.Round(h*scale));
        int sampleCount=settings.Quality=="High"?highSamples:requestedSamples;
        if(Width==w&&Height==h&&SceneWidth==sw&&SceneHeight==sh&&Samples==sampleCount)return;
        ClearTargets();Width=w;Height=h;SceneWidth=sw;SceneHeight=sh;msaa=new(sw,sh,sampleCount,true);Samples=msaa.Samples;opaque=new(sw,sh);complete=new(sw,sh);graded=new(sw,sh);blur1=new(Math.Max(1,sw/4),Math.Max(1,sh/4));blur2=new(Math.Max(1,sw/4),Math.Max(1,sh/4));
    }
    public void Render(NoteEngine notes,Camera camera,Settings settings,double time,HarmonySnapshot? harmony=null,bool present=true)
    {
        if(msaa==null)return;currentSettings=settings;
        if(present)try{presenter?.Resize(Width,Height);if(presenter!=null&&time-lastDisplayCheck>1){presenter.RefreshDisplay();lastDisplayCheck=time;}}catch(Exception e){FallBack(e);}
        if(scene.Id!=settings.Instrument){scene.Load(settings.Instrument,settings);camera.Configure(scene.Frame.Views);camera.Update(notes,0,Width,Height);}
        scene.Update(notes,camera,settings,time,(float)Math.Clamp(time-previous,0,.1),SceneWidth,SceneHeight,harmony);previous=time;
        gpuTimer.Begin();
        RenderKeyOptics(camera,settings);
        GL.Disable(EnableCap.FramebufferSrgb);msaa.Bind();GL.DepthMask(true);GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.Blend);GL.Disable(EnableCap.CullFace);UsePost();post.Set("mode",0);Quad();
        if(Frames==2&&Program.Arguments.Contains("--debug-hdr")){msaa.ResolveTo(opaque!);GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,opaque!.Fbo);float[] sample=new float[4];GL.ReadPixels(10,Height-10,1,1,PixelFormat.Rgba,PixelType.Float,sample);File.WriteAllText(Path.Combine(Program.DataRoot,"background-pixel.json"),System.Text.Json.JsonSerializer.Serialize(sample));msaa.Bind();}
        if(minShading!=null){GL.Enable((EnableCap)0x8C36);minShading(1);}
        float renderScale=(float)SceneHeight/Height;
        scene.Draw(camera,settings,0,SceneWidth,SceneHeight,0,renderScale);msaa.ResolveTo(opaque!);opaque!.GenerateMipmaps();CaptureKeyMistDepth();
        msaa.Bind();scene.Draw(camera,settings,opaque!.Texture,SceneWidth,SceneHeight,1,renderScale);scene.Draw(camera,settings,opaque.Texture,SceneWidth,SceneHeight,2,renderScale);
        if(minShading!=null)GL.Disable((EnableCap)0x8C36);
        msaa.ResolveTo(complete!);GL.Disable(EnableCap.DepthTest);GL.Disable(EnableCap.Blend);
        if(Frames==2&&Program.Arguments.Contains("--debug-hdr")){GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,complete!.Fbo);float[] sample=new float[Width*Height*4];GL.ReadPixels(0,0,Width,Height,PixelFormat.Rgba,PixelType.Float,sample);File.WriteAllText(Path.Combine(Program.DataRoot,"hdr-stats.json"),System.Text.Json.JsonSerializer.Serialize(new{finite=sample.Count(float.IsFinite),nonFinite=sample.Count(x=>!float.IsFinite(x)),min=sample.Where(float.IsFinite).Min(),max=sample.Where(float.IsFinite).Max(),sample=sample.Take(4).Select(x=>x.ToString("R"))}));}
        // Alias the unused bloom sampler to the safe source during extraction /
        // blur. Even conditional access to an attached texture is feedback in GL 3.3.
        UsePost();post.Set("scene",0);post.Set("bloom",0);post.Set("mode",1);blur1!.Bind();Bind(complete!.Texture,0);Quad();post.Set("mode",2);post.Set("direction",new Vector2((float)SceneWidth/Width/blur1.Width,0));blur2!.Bind();Bind(blur1.Texture,0);Quad();post.Set("direction",new Vector2(0,(float)SceneHeight/Height/blur1.Height));blur1.Bind();Bind(blur2.Texture,0);Quad();
        if(present){try{Composite(presenter!=null);gpuTimer.End();presenter?.Present();}catch(Exception e)when(presenter!=null){gpuTimer.End();FallBack(e);Composite(false);}}
        else{captureTarget??=new(Width,Height);Composite(false,captureTarget);gpuTimer.End();}
        GL.ActiveTexture(TextureUnit.Texture0);GL.BindVertexArray(0);Frames++;
    }
    void Composite(bool windowsOutput,RenderTarget? capture=null,bool? validateHdr=null,float? validationSdrWhite=null,bool resolvedInput=false){
        var s=currentSettings!;bool hdr=validateHdr??(windowsOutput&&presenter!.HdrEnabled&&s.DisplayMode!="SDR");
        UsePost();post.Set("mode",4);post.Set("scene",0);post.Set("bloom",1);post.Set("windowsOutput",windowsOutput?1:0);post.Set("hdrOutput",hdr?1:0);
        var grading=HdrGrading.Resolve(s,presenter?.PeakReported==true?presenter.PeakNits:null);
        post.Set("paperWhite",grading.PaperWhite);post.Set("peakNits",grading.PeakNits);post.Set("colorRichness",s.ColorRichness);
        post.Set("sdrWhite",validationSdrWhite??presenter?.SdrWhiteNits??80);
        post.Set("exposure",s.Exposure);post.Set("glow",s.Glow);
        // Preserve scene-linear resolves for transmission and bloom. Only final
        // presentation grades individual samples, so highlights retain coverage.
        graded!.Bind();Bind(complete!.Texture,0);Bind(blur1!.Texture,1);
        GL.ActiveTexture(TextureUnit.Texture2);GL.BindTexture(TextureTarget.Texture2DMultisample,msaa!.Texture);
        post.Set("samples",Samples);post.Set("resolvedInput",resolvedInput?1:0);Quad();
        GL.ActiveTexture(TextureUnit.Texture2);GL.BindTexture(TextureTarget.Texture2DMultisample,0);
        if(capture!=null)capture.Bind();else if(windowsOutput)presenter!.Bind();else{GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);GL.Viewport(0,0,Width,Height);}
        post.Set("mode",3);post.Set("resolution",new Vector2(Width,Height));Bind(graded.Texture,0);Quad();
    }
    void UsePost(){post.Use();post.Set("sceneMs",2);}
    void Quad(){GL.BindVertexArray(vao);GL.DrawArrays(PrimitiveType.Triangles,0,3);}static void Bind(int id,int unit){GL.ActiveTexture(TextureUnit.Texture0+unit);GL.BindTexture(TextureTarget.Texture2D,id);}
    public Bitmap Capture(bool composite=true){captureTarget??=new(Width,Height);if(composite)Composite(false,captureTarget);else captureTarget.Bind();GL.ReadBuffer(ReadBufferMode.ColorAttachment0);var b=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);var data=b.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.WriteOnly,b.PixelFormat);try{GL.ReadPixels(0,0,Width,Height,OpenTK.Graphics.OpenGL4.PixelFormat.Bgra,PixelType.UnsignedByte,data.Scan0);}finally{b.UnlockBits(data);GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);}b.RotateFlip(RotateFlipType.RotateNoneFlipY);return b;}
    public int CheckFiniteHdr()=>CheckFinite(complete!);
    static int CheckFinite(RenderTarget target){GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,target.Fbo);var values=new float[target.Width*target.Height*4];GL.ReadPixels(0,0,target.Width,target.Height,PixelFormat.Rgba,PixelType.Float,values);int bad=values.Count(x=>!float.IsFinite(x));GL.BindFramebuffer(FramebufferTarget.Framebuffer,0);if(bad>0)throw new InvalidOperationException($"Render buffer contains {bad} non-finite values");return bad;}
    public void CheckError(){var e=GL.GetError();if(e!=ErrorCode.NoError)throw new InvalidOperationException("OpenGL: "+e);}
    void ClearTargets(){ClearKeyOptics();msaa?.Dispose();opaque?.Dispose();complete?.Dispose();graded?.Dispose();blur1?.Dispose();blur2?.Dispose();captureTarget?.Dispose();msaa=opaque=complete=graded=blur1=blur2=captureTarget=null;}
    public object? CheckOutput()=>presenter?.InspectOutput();
    public unsafe object? ValidateSdrPresentation(string directory){
        if(presenter==null||currentSettings?.DisplayMode!="SDR")return null;
        using var actual=presenter.CaptureSdrForValidation();using var expected=Capture();actual.Save(Path.Combine(directory,"d3d-sdr-readback.png"));
        var a=actual.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadOnly,actual.PixelFormat);var b=expected.LockBits(new Rectangle(0,0,Width,Height),ImageLockMode.ReadOnly,expected.PixelFormat);
        long total=0;int max=0;try{for(int y=0;y<Height;y++){byte* p=(byte*)a.Scan0+y*a.Stride;byte* q=(byte*)b.Scan0+y*b.Stride;for(int x=0;x<Width;x++)for(int c=0;c<3;c++){int error=Math.Abs(p[x*4+c]-q[x*4+c]);total+=error;max=Math.Max(max,error);}}}finally{actual.UnlockBits(a);expected.UnlockBits(b);}
        double mean=(double)total/(Width*Height*3);if(mean>.2||max>2)throw new InvalidOperationException($"D3D output orientation/color mismatch: mean {mean}, max {max}");
        return new{meanByteError=mean,maxByteError=max,comparison="D3D shared presentation texture against independent OpenGL SDR capture"};
    }
    public void Dispose(){presenter?.Dispose();gpuTimer.Dispose();ClearTargets();scene.Dispose();post.Dispose();previousScene?.Dispose();previousPost?.Dispose();GL.DeleteVertexArray(vao);}
}
