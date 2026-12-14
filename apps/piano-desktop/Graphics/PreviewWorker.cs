using System.Diagnostics;
using Arsenal.Piano.Core;
using OpenTK.GLControl;
using OpenTK.Windowing.Common;

namespace Arsenal.Piano.Graphics;

// All GL and V8 objects live on this STA. No UI control, MIDI device or performance
// state crosses the boundary. Mailboxes are bounded to one frame per visible card.
internal sealed class PreviewWorker : IDisposable
{
    internal sealed record Request(string Id, Settings Settings, int Width, int Height, bool Hover=false,
        string Kind="instrument", string? Source=null, ShaderDials? Dials=null, bool Paused=false,int Epoch=0);
    internal sealed record Frame(string Id, Bitmap? Image, double Milliseconds, string Status, long Number,Request Request);
    static bool Same(Request a,Request b)=>a.Id==b.Id&&a.Width==b.Width&&a.Height==b.Height&&a.Kind==b.Kind&&a.Source==b.Source&&a.Dials==b.Dials&&a.Epoch==b.Epoch&&
        a.Settings.Soundboard==b.Settings.Soundboard&&a.Settings.SpaceBrightness==b.Settings.SpaceBrightness&&a.Settings.SpaceDepth==b.Settings.SpaceDepth&&
        a.Settings.SpaceStars==b.Settings.SpaceStars&&a.Settings.SpaceClouds==b.Settings.SpaceClouds&&a.Settings.SpaceSpeed==b.Settings.SpaceSpeed&&
        a.Settings.BodyFlow==b.Settings.BodyFlow&&a.Settings.BodyGlow==b.Settings.BodyGlow&&a.Settings.Lid==b.Settings.Lid&&
        a.Settings.KeyLook==b.Settings.KeyLook&&a.Settings.KeyMist==b.Settings.KeyMist&&a.Settings.KeyOpticalDepth==b.Settings.KeyOpticalDepth&&a.Settings.KeyFlowSpeed==b.Settings.KeyFlowSpeed&&a.Settings.KeyPatternGlow==b.Settings.KeyPatternGlow&&a.Settings.KeyPatternStrength==b.Settings.KeyPatternStrength&&
        a.Settings.UnderKey==b.Settings.UnderKey&&a.Settings.RuneSet==b.Settings.RuneSet&&a.Settings.ScaleStyle==b.Settings.ScaleStyle&&a.Settings.ScaleChoice==b.Settings.ScaleChoice&&a.Settings.ScaleTonic==b.Settings.ScaleTonic&&a.Settings.ScaleHighlight==b.Settings.ScaleHighlight&&
        a.Settings.Instrument==b.Settings.Instrument&&a.Settings.Lighting==b.Settings.Lighting&&a.Settings.Exposure==b.Settings.Exposure&&a.Settings.Glow==b.Settings.Glow&&a.Settings.Reflection==b.Settings.Reflection&&a.Settings.NoteLight==b.Settings.NoteLight&&a.Settings.Palette==b.Settings.Palette&&a.Settings.Motion==b.Settings.Motion;
    readonly object gate=new();
    readonly AutoResetEvent changed=new(false);
    readonly Dictionary<string,Frame> frames=[];
    Request[] requests=[];
    readonly Thread thread;
    readonly Form host;
    readonly GLControl gl;
    readonly IGraphicsContext context;
    bool stopping;
    public int ResidentCount {get;private set;}
    public long RenderedFrames {get;private set;}
    public string Failure {get;private set;}="";
    public PreviewWorker(){
        // GLFW window creation/destruction is main-thread only. Create the hidden
        // surface here, detach its context, then transfer GL ownership to the worker.
        host=new Form{ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,Size=new Size(16,16)};
        gl=new GLControl(new GLControlSettings{APIVersion=new Version(3,3),Profile=ContextProfile.Core,NumberOfSamples=0}){Size=new Size(16,16)};
        host.Controls.Add(gl);_ = host.Handle;_ = gl.Handle;gl.MakeCurrent();context=gl.Context!;context.MakeNoneCurrent();
        thread=new(Run){IsBackground=true,Name="Piano preview renderer"};thread.SetApartmentState(ApartmentState.STA);thread.Start();
    }
    public void Submit(IEnumerable<Request> values){lock(gate){if(stopping)return;requests=values.Take(3).ToArray();foreach(var id in frames.Keys.Where(k=>!requests.Any(r=>Same(r,frames[k].Request))).ToArray()){frames[id].Image?.Dispose();frames.Remove(id);}}changed.Set();}
    public Frame[] Drain(){lock(gate){var result=frames.Values.ToArray();frames.Clear();return result;}}
    void Deliver(Frame frame){lock(gate){if(stopping||!requests.Any(r=>Same(r,frame.Request))){frame.Image?.Dispose();return;}if(frames.Remove(frame.Id,out var old))old.Image?.Dispose();frames[frame.Id]=frame;}}
    void Run()
    {
        var slots=new Dictionary<string,Slot>();var failed=new Dictionary<string,Request>();
        try{
            context.MakeCurrent();
            var clock=Stopwatch.StartNew();
            try{while(true){
                Request[] wanted;lock(gate){if(stopping)break;wanted=requests;}
                // Keep only the visible working set. No ever-growing scene cache.
                foreach(var id in slots.Keys.Where(id=>!wanted.Any(r=>r.Id==id)).ToArray()){slots[id].Dispose();slots.Remove(id);}
                foreach(var id in failed.Keys.Where(id=>!wanted.Any(r=>Same(r,failed[id]))).ToArray())failed.Remove(id);ResidentCount=slots.Count;
                double now=clock.Elapsed.TotalSeconds;
                var next=wanted.Where(r=>!failed.ContainsKey(r.Id)&&(!slots.TryGetValue(r.Id,out var slot)||slot.Due<=now))
                    .OrderByDescending(r=>r.Hover).ThenBy(r=>slots.TryGetValue(r.Id,out var s)?s.Due:0).FirstOrDefault();
                if(next==null){changed.WaitOne(8);continue;}
                try{
                    var watch=Stopwatch.StartNew();
                    if(!slots.TryGetValue(next.Id,out var slot)){slot=new(next);slots.Add(next.Id,slot);ResidentCount=slots.Count;}
                    double loaded=watch.Elapsed.TotalMilliseconds;var picture=slot.Render(next);double ms=watch.Elapsed.TotalMilliseconds;
                    // Back off proportionally to actual cost; never queue missed frames.
                    slot.Due=clock.Elapsed.TotalSeconds+Math.Max(next.Hover?1.0/24:1.0/12,(ms-loaded)/1000*2);
                    RenderedFrames++;Deliver(new(next.Id,picture,ms,slot.Status,RenderedFrames,next));
                }catch(Exception ex){if(slots.Remove(next.Id,out var broken))broken.Dispose();failed[next.Id]=next;Deliver(new(next.Id,null,0,"Preview unavailable: "+ex.Message,RenderedFrames,next));}
            }}finally{foreach(var slot in slots.Values)slot.Dispose();ResidentCount=0;}
        }catch(Exception ex){Failure=ex.Message;}
        finally{context.MakeNoneCurrent();lock(gate){foreach(var f in frames.Values)f.Image?.Dispose();frames.Clear();}}
    }
    sealed class Slot : IDisposable
    {
        readonly CollectionRenderer? renderer;
        readonly ScratchRenderer? shader;
        readonly Settings settings;
        readonly Camera camera;
        readonly NoteEngine notes=new();
        readonly Stopwatch clock=Stopwatch.StartNew();
        double time,prior;int beat=-1,epoch;float yaw,elevation,distance;
        public double Due;
        public string Status=>shader?.Status??"LIVE";
        public Slot(Request r){
            settings=r.Settings with{Input="",Output="",Follow=false,View="Hero",Quality="High",DisplayMode="SDR"};camera=new(settings);
            if(r.Kind=="shader"){shader=new();return;}
            renderer=new();try{renderer.ReloadScene(settings,camera);
                if(r.Kind!="instrument"){
                    camera.Preset("Custom");settings.TargetX=0;settings.TargetY=r.Kind=="rune"?-.95f:0;settings.TargetZ=r.Kind=="rune"?3.5f:0;
                    settings.Distance=r.Kind=="rune"?10:32;settings.Yaw=.12f;settings.Elevation=r.Kind=="rune"?.12f:.95f;settings.FieldOfView=32;camera.Configure(new());
                }
                yaw=settings.Yaw;elevation=settings.Elevation;distance=settings.Distance;
            }catch{renderer.Dispose();throw;}
        }
        public Bitmap Render(Request r){
            double elapsed=clock.Elapsed.TotalSeconds,delta=Math.Max(0,elapsed-prior),dt=Math.Min(delta,.1);prior=elapsed;if(!r.Paused)time+=delta;
            if(epoch!=r.Epoch){time=0;epoch=r.Epoch;}
            if(shader!=null)return shader.Render(r.Source??"",r.Width,r.Height,time,r.Dials??new());
            settings.KeyMist=r.Settings.KeyMist;settings.KeyOpticalDepth=r.Settings.KeyOpticalDepth;
            settings.Soundboard=r.Settings.Soundboard;settings.SpaceBrightness=r.Settings.SpaceBrightness;settings.SpaceDepth=r.Settings.SpaceDepth;
            settings.SpaceStars=r.Settings.SpaceStars;settings.SpaceClouds=r.Settings.SpaceClouds;settings.SpaceSpeed=r.Settings.SpaceSpeed;
            settings.BodyFlow=r.Settings.BodyFlow;settings.BodyGlow=r.Settings.BodyGlow;settings.Lid=r.Settings.Lid;
            settings.KeyFlowSpeed=r.Settings.KeyFlowSpeed;settings.KeyPatternGlow=r.Settings.KeyPatternGlow;settings.KeyPatternStrength=r.Settings.KeyPatternStrength;
            settings.KeyLook=r.Settings.KeyLook;settings.Motion=r.Settings.Motion;settings.UnderKey=r.Settings.UnderKey;settings.RuneSet=r.Settings.RuneSet;
            settings.ScaleHighlight=r.Settings.ScaleHighlight;settings.ScaleChoice=r.Settings.ScaleChoice;settings.ScaleTonic=r.Settings.ScaleTonic;settings.ScaleStyle=r.Settings.ScaleStyle;
            settings.Exposure=r.Settings.Exposure;settings.Glow=r.Settings.Glow;settings.Reflection=r.Settings.Reflection;settings.NoteLight=r.Settings.NoteLight;settings.Lighting=r.Settings.Lighting;settings.Palette=r.Settings.Palette;
            int step=(int)(time/.6);if(step!=beat){notes.Panic();int[] melody=[60,64,67,71,69,65,62,67];foreach(int n in new[]{48+step/4%3,55,melody[step%8]})notes.Message(NoteEngine.Pack(0x90,n,92),time);beat=step;}
            if(time% .6>.42)foreach(int n in Enumerable.Range(21,88))notes.Message(NoteEngine.Pack(0x80,n,0),time);
            notes.Step(time,(float)dt);
            settings.Yaw=yaw+(float)Math.Sin(time*.28)*.09f;settings.Elevation=elevation+(float)Math.Sin(time*.21)*.025f;
            settings.Distance=distance*(1+(float)Math.Sin(time*.17)*.025f);
            renderer!.Resize(r.Width,r.Height,settings);camera.Update(notes,(float)dt,r.Width,r.Height);renderer.Render(notes,camera,settings,time,present:false);renderer.CheckError();
            return renderer.Capture(false);
        }
        public void Dispose(){renderer?.Dispose();shader?.Dispose();}
    }
    public void Dispose(){
        lock(gate){if(stopping)return;stopping=true;}changed.Set();
        void Cleanup(){gl.Dispose();host.Dispose();changed.Dispose();}
        if(thread.Join(0)){Cleanup();return;}
        // Never destroy a context while a driver call is still using it. Finish
        // cleanup on the UI thread after the render thread has actually exited.
        var reaper=new System.Windows.Forms.Timer{Interval=250};reaper.Tick+=(_,_)=>{if(thread.IsAlive)return;reaper.Stop();reaper.Dispose();Cleanup();};reaper.Start();
    }
}
