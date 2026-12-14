using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using Arsenal.Engine.Lifetime;
using Arsenal.Engine.Direct3D12;
using Arsenal.Piano.Core;
using Arsenal.Piano.Direct3D12;
using Arsenal.Piano.Graphics;
using Arsenal.Piano.Platform;
using Arsenal.Piano.Scripting;
using NMatrix=System.Numerics.Matrix4x4;

namespace Arsenal.Piano;

/// <summary>Opt-in migration host. Music/camera lifetime is separate from GPU lifetime.</summary>
public sealed class DirectXWindow : Form
{
    readonly Settings settings;
    readonly NoteEngine notes=new();
    readonly WindowsMidi midi=new(Program.UseMidiBroker);
    readonly Camera camera;
    readonly V8SceneRuntime runtime;
    readonly UI.PresentationSurface surface=new(){Dock=DockStyle.Fill};
    readonly Label status=new(){AutoSize=true,Padding=new Padding(10,8,5,0)};
    readonly UI.StudioCombo midiInput=new(){Width=240};
    readonly UI.StudioButton midiConnect=new(){Text="Connect input",AutoSize=true},midiRelease=new(){Text="Release device",AutoSize=true};
    readonly Label midiStatus=new(){AutoSize=true,Padding=new Padding(5,8,5,0)};
    string? midiCatalog;
    double nextMidiRefresh;
    bool refreshingMidi;
    readonly System.Windows.Forms.Timer timer=new(){Interval=8};
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly double midiEpoch=WindowsMidi.Now;
    readonly Dictionary<Keys,int> down=[];
    readonly bool smoke=Program.Arguments.Contains("--d3d-smoke");
    readonly List<object> lifecycle=[],captures=[];
    readonly List<double> cpuTimes=[],intervals=[],gpuTimes=[];
    readonly List<string> validation=[];
    readonly HashSet<int> smokeSteps=[];
    GraphicsDevice? graphics;
    WindowPresenter? presenter;
    LivePianoRenderer? renderer;
    double lastPump,lastRender,epoch=-1,nextDemo,offDemo,displayTick;
    float sdrWhite=80;
    bool ready,rendering,closing,demo,fullscreen,shutdown,gpuCleanupPending;
    int demoStep,recreations,maxInFlight,maxUpload,reuseChecks,totalPresents,readbacks,totalResizes,smokeResizeStep;
    bool smokeResizePending;
    Size smokeResizeSize;
    double nextSmokeResize;
    bool minimizeInputPassed,recreateStatePassed,restored;
    bool recreatePixelsPassed,recreateQueuePassed;
    SceneCamera? frozenCamera;
    System.Numerics.Vector3 frozenEye;
    float[]? recreateReference;
    double recreateMaxError;
    Point mouse;
    Rectangle restore;
    readonly string output;
    string? pendingCapture;
    double Now=>clock.Elapsed.TotalSeconds;
    [DllImport("user32.dll")]static extern bool PeekMessage(out NativeMessage message,nint window,uint min,uint max,uint remove);
    [StructLayout(LayoutKind.Sequential)]struct NativeMessage{public nint Window;public uint Message;public nuint WParam;public nint LParam;public uint Time;public Point Point;public uint Private;}

    public DirectXWindow()
    {
        try {
        // Read preferences without rewriting them or auto-opening a MIDI port.
        settings=Settings.Load(Path.Combine(Program.DataRoot,"settings.json"),out _) with {Instrument="glass-piano",KeyLook="original",Soundboard="wood",BodyFlow="off"};
        if(Program.Arguments.Contains("--sdr"))settings.DisplayMode="SDR";
        output=Path.GetFullPath(Program.Option("--smoke-dir")??Path.Combine(Program.DataRoot,"directx"));
        camera=new(settings);runtime=new(SceneAsset.Resource,watchdog:true);runtime.Load("glass-piano",settings);camera.Configure(runtime.State.Asset.Views);
        Text="Arsenal Piano · DirectX 12 preview"+(Program.UseMidiBroker?" · Persistent MIDI Test":"");BackColor=Color.FromArgb(11,18,27);ForeColor=Color.FromArgb(224,233,242);Font=new Font("Segoe UI",10);
        ClientSize=new Size(1440,900);MinimumSize=new Size(640,400);StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;
        if(Program.Option("--size") is string size){var p=size.Split('x');if(p.Length==2&&int.TryParse(p[0],out int w)&&int.TryParse(p[1],out int h))ClientSize=new Size(w,h);}
        var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=82,AutoSize=true,WrapContents=true,Padding=new Padding(8),BackColor=Color.FromArgb(19,29,42)};
        var view=new UI.StudioCombo{Width=135};view.Items.AddRange(["Hero","Performance","Dynamic","Action","Overhead"]);view.SelectedItem=settings.View;
        view.SelectedIndexChanged+=(_,_)=>{camera.Preset(view.Text);surface.Focus();};bar.Controls.Add(view);
        var range=new UI.StudioCombo{Width=125};range.Items.AddRange(["Auto HDR","SDR"]);range.SelectedItem=settings.DisplayMode;
        range.SelectedIndexChanged+=(_,_)=>{settings.DisplayMode=range.Text;surface.Focus();};bar.Controls.Add(range);
        var demoButton=new UI.StudioButton{Text="Play / stop demo",AutoSize=true};demoButton.Click+=(_,_)=>ToggleDemo();bar.Controls.Add(demoButton);
        if(Program.HardwareMidiEnabled){RefreshMidiDevices();midiInput.SelectedIndexChanged+=(_,_)=>{if(!refreshingMidi)ChangeMidiInput();};}
        else{midiInput.Items.Add("MIDI disabled for this session");midiInput.SelectedIndex=0;midiInput.Enabled=false;}
        midiConnect.Click+=(_,_)=>{if(midi.InputConnected)MidiAction(()=>{ClearMidiPerformance();midi.DisconnectInput();});else ChangeMidiInput();};
        midiRelease.Click+=(_,_)=>MidiAction(()=>{ClearMidiPerformance();midi.DisconnectInput();midi.ReleaseInput();});
        bar.Controls.AddRange([midiInput,midiConnect,midiRelease,midiStatus]);UpdateMidiControls();
        if(Program.UseMidiBroker){
            var retry=new UI.StudioButton{Text="Retry MIDI helper",AutoSize=true};
            retry.Click+=(_,_)=>{MidiAction(midi.RetryInputHost);nextMidiRefresh=0;RefreshMidiDevices();};bar.Controls.Add(retry);
            var stopMidi=new UI.StudioButton{Text="Release / stop helper",AutoSize=true};
            stopMidi.Click+=(_,_)=>MidiAction(()=>{ClearMidiPerformance();midi.DisconnectInput();midi.StopInputHost();});bar.Controls.Add(stopMidi);
        }
        var reset=new UI.StudioButton{Text="Rebuild graphics",AutoSize=true};reset.Click+=(_,_)=>RecreateGraphics();bar.Controls.Add(reset);
        bar.Controls.Add(status);Controls.Add(surface);Controls.Add(bar);surface.BringToFront();
        surface.MouseDown+=(_,e)=>{mouse=e.Location;surface.Focus();};
        surface.MouseMove+=(_,e)=>{if(e.Button==MouseButtons.Left)camera.Orbit(e.X-mouse.X,e.Y-mouse.Y);if(e.Button==MouseButtons.Right)camera.Pan(e.X-mouse.X,e.Y-mouse.Y);mouse=e.Location;};
        surface.MouseWheel+=(_,e)=>camera.Zoom(e.Delta);
        KeyDown+=KeyPressed;KeyUp+=KeyReleased;Deactivate+=(_,_)=>ReleaseKeyboard();
        Shown+=(_,_)=>{CreateGpuResources();ready=true;demo=smoke||Program.Arguments.Contains("--demo");timer.Start();Application.Idle+=OnIdle;surface.Focus();};
        timer.Tick+=(_,_)=>{if(!ready||closing||rendering)return;RefreshMidiDevices();Pump();if(smoke&&epoch>=0)Smoke();if(WindowState!=FormWindowState.Minimized)Render();};
        FormClosing+=(_,_)=>{closing=true;ready=false;timer.Stop();Application.Idle-=OnIdle;};
        FormClosed+=(_,_)=>Shutdown();
        } catch(Exception error) {Cleanup.Preserve(error,Dispose);throw;}
    }
    void UpdateMidiControls()
    {
        midiConnect.Text=midi.InputConnected?"Disconnect input":"Connect input";
        midiConnect.Enabled=Program.HardwareMidiEnabled&&(midi.InputConnected||midiInput.SelectedItem is WindowsMidi.Device{Id:>=0});
        midiRelease.Enabled=Program.HardwareMidiEnabled&&midi.RetainedInput!=null;
    }
    void ClearMidiPerformance(){notes.Panic();down.Clear();offDemo=0;midi.Queue.Clear();}
    void MidiAction(Action action,bool updateStatus=true)
    {
        try{action();if(updateStatus)midiStatus.Text=midi.InputStatus;}
        catch(Exception error)when(error is IOException or InvalidOperationException or AggregateException){midiStatus.Text=error.Message;}
        finally{UpdateMidiControls();}
    }
    void ChangeMidiInput()
    {
        if(midiInput.SelectedItem is not WindowsMidi.Device device)return;
        MidiAction(()=>{ClearMidiPerformance();midi.DisconnectInput();midi.OpenInput(device);});
    }
    void RefreshMidiDevices()
    {
        if(!Program.HardwareMidiEnabled||Now<nextMidiRefresh)return;
        nextMidiRefresh=Now+1.5;
        MidiAction(()=>{
            var devices=midi.EnumerateInputs();string signature=string.Join("|",devices.Select(d=>$"{d.Id}:{d.Identity}"));
            if(signature==midiCatalog){if(Program.UseMidiBroker)midiStatus.Text=midi.InputStatus;return;}
            bool wasListening=midi.InputConnected;
            var wanted=(midiInput.SelectedItem as WindowsMidi.Device)?.Endpoint;
            midi.ObserveInputs(devices);
            var selected=wanted==null?null:MidiEndpoint.Unique(devices.Select(d=>d.Endpoint),wanted.Identity);
            refreshingMidi=true;
            try{midiInput.Items.Clear();midiInput.Items.AddRange(devices.ToArray());midiInput.SelectedIndex=Math.Max(0,devices.FindIndex(d=>d.Id==selected?.Id));}
            finally{refreshingMidi=false;}
            midiCatalog=signature;
            if(wasListening&&!midi.InputConnected)ClearMidiPerformance();
            midiStatus.Text=midi.InputStatus;
        },updateStatus:false);
    }
    void Shutdown()
    {
        if(shutdown)return;shutdown=true;closing=true;ready=false;
        timer.Stop();Application.Idle-=OnIdle;
        Cleanup.Run(DisposeGraphics,()=>runtime?.Dispose(),midi.Dispose,timer.Dispose);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)Cleanup.Run(Shutdown,()=>base.Dispose(true));else base.Dispose(false);
    }
    void CreateGpuResources()
    {
        if(gpuCleanupPending)throw new InvalidOperationException("The previous GPU has not retired; restart the preview after it exits.");
        try {
        graphics=new GraphicsDevice(smoke||Program.Arguments.Contains("--d3d-debug"));
        presenter=new WindowPresenter(graphics,surface.Handle,Math.Max(1,surface.Width),Math.Max(1,surface.Height),Program.Arguments.Contains("--d3d-sdr-format"));
        sdrWhite=presenter.HdrDisplay?DisplayColor.SdrWhiteNits(presenter.Display):80;
        renderer=new LivePianoRenderer(graphics,runtime.State,presenter.Format);renderer.Prepare(presenter.Width,presenter.Height);
        } catch(Exception error) {Cleanup.Preserve(error,DisposeGraphics);throw;}
    }
    void DisposeGraphics()
    {
        var oldGraphics=graphics;var oldRenderer=renderer;var oldPresenter=presenter;
        if(oldGraphics==null)return;
        graphics=null;renderer=null;presenter=null;
        maxInFlight=Math.Max(maxInFlight,oldGraphics.MaxFramesInFlight);reuseChecks+=oldGraphics.SlotReuseChecks;
        gpuTimes.AddRange(oldGraphics.GpuMilliseconds);
        if(oldRenderer!=null)maxUpload=Math.Max(maxUpload,oldRenderer.MaxUploadBytes);
        if(oldPresenter!=null){totalPresents+=(int)oldPresenter.Presents;readbacks+=oldPresenter.ImageReadbacks;totalResizes+=oldPresenter.ResizeCount;}
        try{Cleanup.Run(()=>oldRenderer?.Dispose(),()=>oldPresenter?.Dispose(),oldGraphics.Dispose);}
        finally{
            // A retirement failure retains its graph in RetirementScope, even
            // when this Form closes. Never silently create another device then.
            gpuCleanupPending=oldGraphics.CleanupPending;
            validation.AddRange(oldGraphics.ValidationMessages);
        }
    }
    void RecreateGraphics()
    {
        var before=(notes.Strikes,notes.SoundingCount,notes.Pedal,midi.Generation,runtime.State.Revision,camera.Eye,camera.Target);
        DisposeGraphics();
        if(smoke&&frozenCamera!=null){
            // Synthetic callback packets arrive while no graphics owner exists.
            // The same production queue must preserve both note-off and pedal-up.
            midi.Queue.Enqueue(new(NoteEngine.Pack(0x81,61,0),midiEpoch+Now,midi.Generation));
            midi.Queue.Enqueue(new(NoteEngine.Pack(0xB1,64,0),midiEpoch+Now,midi.Generation));
        }
        CreateGpuResources();recreations++;
        var after=(notes.Strikes,notes.SoundingCount,notes.Pedal,midi.Generation,runtime.State.Revision,camera.Eye,camera.Target);
        if(before!=after)throw new InvalidOperationException("Graphics recreation changed performance state.");
        recreateStatePassed=true;lifecycle.Add(new{eventName="graphics recreated",time=Now,statePreserved=true,notes.SoundingCount,notes.Pedal,midi.Generation});
    }
    void OnIdle(object? sender,EventArgs e)
    {
        while(ready&&!closing&&!PeekMessage(out _,0,0,0,0)){
            if(WindowState==FormWindowState.Minimized||!Visible||!Render())break;
        }
    }
    bool Render()
    {
        if(closing||rendering||graphics==null||presenter==null||renderer==null||surface.Width<1||surface.Height<1)return false;
        rendering=true;
        try {
            Pump();
            if(presenter.Width!=surface.Width||presenter.Height!=surface.Height){presenter.Resize(surface.Width,surface.Height);renderer.Prepare(surface.Width,surface.Height);}
            if(!graphics.Ready||!presenter.Ready())return false;
            var watch=Stopwatch.StartNew();double now=Now;float dt=(float)Math.Clamp(now-lastRender,0,.1);
            SceneCamera frameCamera;
            System.Numerics.Vector3 eye;
            if(frozenCamera is SceneCamera frozen){frameCamera=frozen;eye=frozenEye;}
            else {
                camera.Update(notes,dt,surface.Width,surface.Height);
                frameCamera=new SceneCamera(Matrix(camera.View),Matrix(camera.Projection),ClipDepth.NegativeOneToOne,surface.Width,surface.Height);
                eye=new(camera.Eye.X,camera.Eye.Y,camera.Eye.Z);
                runtime.Update(notes,frameCamera,settings,now,dt);
            }
            var frame=graphics.BeginFrame();

            renderer.Record(frame,runtime.State,frameCamera,eye,presenter,settings,sdrWhite);
            float[]? captured=null;string? captureName=pendingCapture;
            using(var capture=captureName!=null?presenter.RecordCapture(frame):null){
                graphics.Submit(frame);renderer.Submitted();presenter.Present();
                if(capture!=null)captured=capture.Read();
            }
            if(captured!=null){pendingCapture=null;SaveCapture(captureName!,captured);}
            if(smokeResizePending&&ClientSize==smokeResizeSize&&presenter.Width==surface.Width&&presenter.Height==surface.Height){
                lifecycle.Add(new{eventName="resize presented",step=smokeResizeStep,width=presenter.Width,height=presenter.Height,handles=Process.GetCurrentProcess().HandleCount});
                smokeResizeStep++;smokeResizePending=false;nextSmokeResize=Now+.3;
            }
            if(epoch<0)epoch=Now;
            if(lastRender>0&&now-lastRender<.5&&now-epoch>2){intervals.Add((now-lastRender)*1000);cpuTimes.Add(watch.Elapsed.TotalMilliseconds);if(intervals.Count>20000){intervals.RemoveRange(0,10000);cpuTimes.RemoveRange(0,10000);}}
            lastRender=now;
            if(now-displayTick>1){displayTick=now;presenter.RefreshDisplay();sdrWhite=presenter.HdrDisplay?DisplayColor.SdrWhiteNits(presenter.Display):80;status.Text=$"{(settings.DisplayMode!="SDR"&&presenter.HdrDisplay&&presenter.LinearOutput?"HDR":"SDR")} · {surface.Width} × {surface.Height} · {camera.ShotName} · {runtime.ScriptMs:0.0} ms script";}
            if(captured!=null)CompleteRecoveryCapture(captureName!,captured,frameCamera,eye);
            return true;
        } catch(Exception) when(graphics?.Removed==true) {RecreateGraphics();return false;}
        finally{rendering=false;}
    }
    static NMatrix Matrix(OpenTK.Mathematics.Matrix4 m)=>new(m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44);
    void Send(int status,int note,int velocity)=>notes.Message(NoteEngine.Pack(status,note,velocity),Now);
    void Pump()
    {
        double now=Now;
        if(midi.Queue.Overflowed){notes.Panic();midi.Queue.Clear();}
        while(midi.Queue.TryRead(out var message))if(message.Generation==midi.Generation)notes.Message(message.Data,Math.Clamp(message.Time-midiEpoch,0,now));
        if(demo){
            if(offDemo>0&&now>=offDemo){for(int n=21;n<=108;n++)Send(0x8E,n,0);Send(0xBE,64,0);offDemo=0;}
            if(now>=nextDemo){int[][] chords=[[48,60,61,64,67],[41,53,56,60,63],[45,57,60,64,71],[43,55,59,62,69]];
                foreach(int n in chords[demoStep++%4])Send(0x9E,n,100);nextDemo=now+1.4;offDemo=now+1.1;}
        }
        notes.Step(now,(float)Math.Clamp(now-lastPump,0,.1));lastPump=now;
    }
    void ToggleDemo(){notes.Panic();demo=!demo;nextDemo=0;offDemo=0;surface.Focus();}
    void KeyPressed(object? sender,KeyEventArgs e)
    {
        if(e.KeyCode==Keys.Escape){Close();return;}
        if(e.KeyCode==Keys.F5){ToggleDemo();return;}
        if(e.KeyCode==Keys.F11){fullscreen=!fullscreen;if(fullscreen){restore=Bounds;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;}else{FormBorderStyle=FormBorderStyle.Sizable;Bounds=restore;}return;}
        if(e.KeyCode==Keys.Space){Send(0xB0,64,127);e.SuppressKeyPress=true;return;}
        Keys[] keys=[Keys.A,Keys.W,Keys.S,Keys.E,Keys.D,Keys.F,Keys.T,Keys.G,Keys.Y,Keys.H,Keys.U,Keys.J,Keys.K];
        int i=Array.IndexOf(keys,e.KeyCode);if(i>=0&&!down.ContainsKey(e.KeyCode)){down[e.KeyCode]=60+i;Send(0x90,60+i,100);e.SuppressKeyPress=true;}
    }
    void KeyReleased(object? sender,KeyEventArgs e){if(e.KeyCode==Keys.Space)Send(0xB0,64,0);if(down.Remove(e.KeyCode,out int note))Send(0x80,note,0);}
    void ReleaseKeyboard(){foreach(int note in down.Values)Send(0x80,note,0);down.Clear();Send(0xB0,64,0);}
    void Smoke()
    {
        double t=Now-epoch;
        double seconds=double.TryParse(Program.Option("--seconds"),out var duration)?Math.Max(15,duration):16;
        if(t>seconds+15){FinishSmoke();return;}
        void At(int id,double time,Action action){if(t>=time&&smokeSteps.Add(id))action();}
        At(0,1.8,()=>CaptureOutput("hdr"));
        At(1,3,()=>{ClientSize=new Size(853,479);lifecycle.Add(new{eventName="resize",width=853,height=479});});
        At(2,4,()=>{demo=false;notes.Panic();WindowState=FormWindowState.Minimized;Send(0x91,61,100);Send(0xB1,64,127);});
        At(3,4.4,()=>Send(0x81,61,0));
        At(4,4.8,()=>{Send(0xB1,64,0);Pump();minimizeInputPassed=WindowState==FormWindowState.Minimized&&notes.SoundingCount==0;});
        At(5,5.2,()=>{WindowState=FormWindowState.Normal;restored=true;demo=true;});
        At(6,6,()=>settings.DisplayMode="SDR");
        At(7,6.8,()=>CaptureOutput("sdr"));
        At(8,7.5,()=>{demo=false;notes.Panic();Send(0x91,61,100);Send(0xB1,64,127);Pump();CaptureOutput("recreate-before");});
        // Keep scene, camera, exposure and size identical across this capture pair.
        if(frozenCamera!=null||pendingCapture?.StartsWith("recreate-",StringComparison.Ordinal)==true)return;
        At(9,8.5,()=>{settings.DisplayMode="Auto HDR";demo=true;camera.Preset("Dynamic");});
        if(t>=9&&smokeResizeStep<8&&!smokeResizePending&&Now>=nextSmokeResize){
            smokeResizeSize=smokeResizeStep%2==0?new Size(1114,762):new Size(1000,700);
            ClientSize=smokeResizeSize;smokeResizePending=true;
        }
        if(smokeResizeStep<8)return;
        At(40,12.5,()=>CaptureOutput("dynamic"));
        if(pendingCapture==null)At(41,seconds,FinishSmoke);
    }
    void CaptureOutput(string name)=>pendingCapture=name;
    void CompleteRecoveryCapture(string name,float[] pixels,SceneCamera frameCamera,System.Numerics.Vector3 eye)
    {
        if(name=="recreate-before"){
            if(notes.SoundingCount!=1||!notes.Pedal)throw new InvalidOperationException("Recovery reference must contain a held, sustained note.");
            frozenCamera=frameCamera;frozenEye=eye;recreateReference=pixels;
            RecreateGraphics();Pump();
            recreateQueuePassed=notes.SoundingCount==0&&!notes.Pedal;
            CaptureOutput("recreate-after");
        } else if(name=="recreate-after"){
            if(recreateReference==null||pixels.Length!=recreateReference.Length)throw new InvalidOperationException("Recovery image dimensions changed.");
            recreateMaxError=0;
            for(int i=0;i<pixels.Length;i++)recreateMaxError=Math.Max(recreateMaxError,Math.Abs(pixels[i]-recreateReference[i]));
            recreatePixelsPassed=recreateMaxError<=.000001;
            lifecycle.Add(new{eventName="held pose recreated",recreateMaxError,recreatePixelsPassed,recreateQueuePassed});
            recreateReference=null;frozenCamera=null;
        }
    }
    unsafe void SaveCapture(string name,float[] pixels)
    {
        if(presenter==null||presenter.Presents==0)return;
        Directory.CreateDirectory(output);int w=presenter.Width,h=presenter.Height;
        if(pixels.Any(v=>!float.IsFinite(v)))throw new InvalidDataException("Nonfinite presentation output.");
        var rgb=pixels.Where((_,i)=>i%4!=3).ToArray();
        if(rgb.Max()-.001f<rgb.Min()||rgb.Count(v=>v>.1f)<w*h/100)throw new InvalidDataException("Empty presentation image.");
        using(var file=File.Create(Path.Combine(output,name+".rgba32f")))using(var writer=new BinaryWriter(file)){writer.Write(w);writer.Write(h);foreach(float value in pixels)writer.Write(value);}
        using var bitmap=new Bitmap(w,h,PixelFormat.Format32bppArgb);
        var bits=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bitmap.PixelFormat);
        bool actualHdr=presenter.LinearOutput&&presenter.HdrDisplay&&settings.DisplayMode!="SDR";
        float reference=actualHdr?HdrGrading.Resolve(settings,presenter.ReportedPeak).PaperWhite:(presenter.HdrDisplay?DisplayColor.SdrWhiteNits(presenter.Display):80);
        byte Encode(float value){if(presenter.LinearOutput){value=Math.Max(0,value*80/reference);value=value<=.0031308f?value*12.92f:1.055f*MathF.Pow(value,1/2.4f)-.055f;}return (byte)Math.Clamp((int)MathF.Round(value*255),0,255);}
        for(int y=0;y<h;y++){byte* row=(byte*)bits.Scan0+y*bits.Stride;for(int x=0;x<w;x++){int p=(y*w+x)*4;row[x*4]=Encode(pixels[p+2]);row[x*4+1]=Encode(pixels[p+1]);row[x*4+2]=Encode(pixels[p]);row[x*4+3]=255;}}
        bitmap.UnlockBits(bits);bitmap.Save(Path.Combine(output,name+".png"));
        captures.Add(new{name,width=w,height=h,format=presenter.Format.ToString(),presenter.HdrDisplay,max=rgb.Max(),min=rgb.Min(),nonBlackComponents=rgb.Count(v=>v>.1f),nonFinite=0,preview="SDR preview; HDR values above reference white clip in this PNG"});
    }
    static object Distribution(IEnumerable<double> values){var a=values.Order().ToArray();return new{count=a.Length,median=a.Length==0?0:a[a.Length/2],p95=a.Length==0?0:a[Math.Min(a.Length-1,(int)(a.Length*.95))],worst=a.Length==0?0:a[^1]};}
    void FinishSmoke()
    {
        demo=false;for(int n=21;n<=108;n++)Send(0x8E,n,0);Send(0xBE,64,0);Pump();
        // Observe release behavior before Panic can hide a stuck input.
        int stuckNotes=notes.SoundingCount;bool stuckPedal=notes.Pedal;notes.Panic();
        var adapter=graphics!.Adapter;bool debug=graphics.DebugLayer;var format=presenter!.Format.ToString();
        string? cleanupFailure=null;
        try{DisposeGraphics();}catch(Exception error){cleanupFailure=Cleanup.Describe(error);}
        bool passed=debug&&captures.Count==5&&minimizeInputPassed&&recreateStatePassed&&recreatePixelsPassed&&recreateQueuePassed&&restored&&totalPresents>50&&reuseChecks>0&&maxInFlight==2&&maxUpload>0&&readbacks==5&&!Program.HardwareMidiEnabled&&validation.Count==0&&cleanupFailure==null&&!gpuCleanupPending&&stuckNotes==0&&!stuckPedal&&smokeResizeStep==8&&totalResizes>=9;
        var receipt=new{utc=DateTimeOffset.UtcNow,passed,backend="Direct3D 12",adapter,debug,format,hardwareMidiEnabled=Program.HardwareMidiEnabled,midiDriverCalls=midi.InputDriverCalls,
            totalPresents,recreations,resizes=totalResizes,presentedResizeCycles=smokeResizeStep,minimizeInputPassed,recreateStatePassed,recreatePixelsPassed,recreateQueuePassed,recreateMaxError,restored,stuckNotes,stuckPedal,maxInFlight,reuseChecks,maxUpload,gpuCleanupPending,cleanupFailure,
            uploadCapacityPerSlot=FrameSlot.UploadCapacity,frameSlots=GraphicsDevice.FrameCount,descriptors=LivePianoRenderer.DescriptorCount+GraphicsDevice.FrameCount,
            readbacks,normalFrameImageReadbacks=0,cpuSubmissionMs=Distribution(cpuTimes),presentCallIntervalsMs=Distribution(intervals),gpuMs=Distribution(gpuTimes),captures,lifecycle,validation,
            limits="Simplified Crystal materials; no full VFX/menu parity. Forced graphics recreation is not physical device-removal proof. Present timing is not display scanout."};
        Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"verification.json"),JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
        if(!passed)throw new InvalidOperationException("DirectX lifecycle checks failed; see verification.json.");Close();
    }
}
