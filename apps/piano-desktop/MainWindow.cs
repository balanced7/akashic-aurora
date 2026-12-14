using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using Arsenal.Engine.Lifetime;
using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
using Arsenal.Piano.Platform;
using OpenTK.GLControl;
using OpenTK.Windowing.Common;
namespace Arsenal.Piano;
public sealed partial class MainWindow : Form
{
    readonly Settings settings;
    readonly string settingsPath=Path.Combine(Program.DataRoot,"settings.json");
    readonly NoteEngine notes=new();
    readonly WindowsMidi midi=new(Program.UseMidiBroker);
    readonly HarmonyWorker harmony;
    readonly Camera camera;
    readonly GLControl canvas;
    readonly UI.PresentationSurface surface=new(){Dock=DockStyle.Fill};
    readonly Panel sidebar=new();
    readonly Panel header=new();
    readonly Label status=new(),chord=new(),caption=new(),modeCaption=new(),displayInfo=new();
    readonly ComboBox input=new UI.StudioCombo(),output=new UI.StudioCombo(),view=new UI.StudioCombo(),palette=new UI.StudioCombo();
    readonly Button demoButton=new UI.StudioButton(),playButton=new UI.StudioButton(),recordButton=new UI.StudioButton();
    readonly Button midiConnect=new UI.StudioButton(),midiRelease=new UI.StudioButton();
    readonly Label midiState=new(){AutoSize=true};
    readonly System.Windows.Forms.Timer poll=new(){Interval=1500};
    readonly System.Windows.Forms.Timer inputPump=new(){Interval=8};
    readonly MidiChase chase=new();
    readonly Dictionary<Keys,int> keyboard=[];
    readonly List<TimedMidi> recording=[];
    readonly List<double> frameTimes=[];
    CollectionRenderer? renderer;
    bool rendering;
    bool ready,closing,refreshing,fullscreen,demo,playing,recordingOn,saveAllowed=true;
    bool unsavedTake;
    double start=WindowsMidi.Now,last,uiTick,demoNext,demoOff,playStart,recordStart,measureStart;
    double lastEngineTime,smokeEpoch=double.NaN;
    int measureWidth,measureHeight;
    int cycleStep;bool cycleReceiptPending;readonly List<object> cycleReceipts=[];
    int resizeStep;readonly List<object> resizeReceipts=[];bool testRecordingStarted;
    int demoStep,songIndex,octave=0,harmonyDemoIndex;
    double harmonyDemoStart=-1;
    bool harmonyCaptured,harmonyDetailCaptured;
    readonly List<TimedMidi> harmonyDemoEvents=HarmonyDemoEvents();
    MidiSong? song;
    Point mouse;
    Rectangle restoreBounds;
    string? screenshot;
    string notice="";
    double noticeUntil;
    readonly bool smoke=Program.Arguments.Contains("--smoke");
    readonly double smokeSeconds=double.TryParse(Program.Option("--seconds"),out double secs)?Math.Clamp(secs,4,600):14;
    bool capturedHero,capturedClose,capturedPerformance,smokeResized,smokeRestored;
    bool minimizedStarted,minimizedFinished,minimizedPumpWorked;
    long minimizedFrames,minimizedStrikes;
    readonly string? smokeDirectory=Program.Option("--smoke-dir");
    [DllImport("user32.dll")]static extern bool PeekMessage(out NativeMessage message,nint window,uint min,uint max,uint remove);
    [StructLayout(LayoutKind.Sequential)]struct NativeMessage{public nint Window;public uint Message;public nuint WParam;public nint LParam;public uint Time;public Point Point;public uint Private;}
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(nint hwnd,int attribute,ref int value,int size);
    static readonly Color Background=Color.FromArgb(14,20,30),PanelColor=Color.FromArgb(21,29,42),Ink=Color.FromArgb(224,233,242),Muted=Color.FromArgb(139,158,180),Accent=Color.FromArgb(117,222,214);
    double Time=>WindowsMidi.Now-start;
    public MainWindow()
    {
        settings=Settings.Load(settingsPath,out var warning);saveAllowed=warning==null;
        harmony=new(settings,()=>Time,SceneAsset.Text("harmony.js"));
        if(Program.Option("--instrument") is string instrument)settings.Instrument=InstrumentCatalog.Find(instrument).Id;
        if(Program.Option("--quality") is string quality)settings.Quality=quality;
        if(Program.Arguments.Contains("--sdr"))settings.DisplayMode="SDR";
        camera=new(settings);Text="Arsenal Piano · Crystal grand";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);BackColor=Background;ForeColor=Ink;Font=new Font("Segoe UI",10);
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1440,880);MinimumSize=new Size(950,640);KeyPreview=true;AllowDrop=true;
        if(Program.Option("--size") is string size){var parts=size.Split('x');if(parts.Length==2&&int.TryParse(parts[0],out int w)&&int.TryParse(parts[1],out int h))ClientSize=new Size(w,h);}
        if(int.TryParse(Program.Option("--screen"),out int screenIndex)&&screenIndex>=0&&screenIndex<Screen.AllScreens.Length){StartPosition=FormStartPosition.Manual;var area=Screen.AllScreens[screenIndex].WorkingArea;Location=new Point(area.X+Math.Max(0,(area.Width-Width)/2),area.Y+Math.Max(0,(area.Height-Height)/2));}
        canvas=new GLControl(new GLControlSettings{APIVersion=new Version(3,3),Profile=ContextProfile.Core,NumberOfSamples=0}){Dock=DockStyle.Fill,BackColor=Background,TabStop=true};
        BuildUi();Controls.Add(canvas);canvas.BringToFront();
        canvas.Load+=(_,_)=>LoadRenderer();
        canvas.Paint+=(_,_)=>{if(ready)RenderFrame();};
        foreach(Control c in new Control[]{canvas,surface}){
            c.MouseDown+=(_,e)=>{c.Focus();mouse=e.Location;};
            c.MouseMove+=(_,e)=>{if(e.Button==MouseButtons.Left)camera.Orbit(e.X-mouse.X,e.Y-mouse.Y);if(e.Button==MouseButtons.Right)camera.Pan(e.X-mouse.X,e.Y-mouse.Y);mouse=e.Location;};
            c.MouseWheel+=(_,e)=>camera.Zoom(e.Delta);
        }
        KeyDown+=OnKeyDown;KeyUp+=OnKeyUp;Deactivate+=(_,_)=>ReleaseKeyboard();
        FormClosing+=OnClosing;FormClosed+=(_,_)=>DisposeRuntime();
        DragEnter+=(_,e)=>{if(e.Data?.GetDataPresent(DataFormats.FileDrop)==true)e.Effect=DragDropEffects.Copy;};
        DragDrop+=(_,e)=>{if(e.Data?.GetData(DataFormats.FileDrop) is string[] files&&files.Length>0)OpenSong(files[0]);};
        poll.Tick+=(_,_)=>RefreshDevices();poll.Start();
        inputPump.Tick+=(_,_)=>{if(ready&&!closing&&!rendering){PumpPerformance(Time);if(smoke)SmokeMinimized(Time-smokeEpoch);}};inputPump.Start();
        Shown+=(_,_)=>{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);RefreshDevices();canvas.Focus();if(Program.Arguments.Contains("--fullscreen"))ToggleFullscreen();if(warning!=null)Notify(warning+" Original file preserved; use Save settings to replace it.",30);};
    }
    void LoadRenderer()
    {
        if(Program.Arguments.Contains("--probe-hdr")||Program.Arguments.Contains("--probe-resize")){
            canvas.MakeCurrent();using var probe=new HdrPresenter(0,16,16);var values=probe.Probe();
            if(Program.Arguments.Contains("--probe-resize")){var rows=new List<object>();for(int i=0;i<40;i++){probe.Resize(800+i%2*37,600+i%2*23);rows.Add(new{step=i,handles=Process.GetCurrentProcess().HandleCount,bytes=Process.GetCurrentProcess().PrivateMemorySize64});}File.WriteAllText(Path.Combine(Program.DataRoot,"resize-probe.json"),JsonSerializer.Serialize(rows));}
            File.WriteAllText(Path.Combine(Program.DataRoot,"hdr-probe.json"),JsonSerializer.Serialize(new{values,device=probe.Diagnostics()},new JsonSerializerOptions{WriteIndented=true}));BeginInvoke(Close);return;
        }
        canvas.MakeCurrent();canvas.Context!.SwapInterval=1;renderer=new();
        if(Program.Arguments.Contains("--render-catalog")){BeginInvoke(ValidateCatalog);return;}
        if(Program.Arguments.Contains("--render-matrix")){BeginInvoke(ValidateVisuals);return;}
        // Establish the saved camera before a live revision can replace the scene.
        // Later visual reloads deliberately preserve the current camera unchanged.
        renderer.ReloadScene(settings,camera);SyncCameraUi();
        if(!Program.Arguments.Contains("--legacy-output")){
            canvas.Controls.Add(surface);surface.CreateControl();renderer.InitializePresentation(surface.Handle,Math.Max(1,canvas.Width),Math.Max(1,canvas.Height));
            surface.Visible=renderer.HasPresenter;
        }
        ready=true;last=Time;StartPreview();StartGallery();
        Application.Idle+=OnIdle;
        if(smoke){Directory.CreateDirectory(smokeDirectory??Path.Combine(Program.DataRoot,"smoke"));demo=true;demoNext=Time;demoButton.Text="Stop demo";camera.Preset("Hero");}
        else if(Program.Arguments.Contains("--demo")){demo=true;demoNext=Time;demoButton.Text="Stop demo";}
    }
    void OnIdle(object? sender,EventArgs e)
    {
        while(ready&&!closing&&!PeekMessage(out _,0,0,0,0))
        {if(WindowState==FormWindowState.Minimized||!Visible)break;RenderFrame();}
    }
    void RenderFrame()
    {
        if(rendering||capturingMenu||!ready||renderer==null||closing||WindowState==FormWindowState.Minimized||canvas.Width<1||canvas.Height<1)return;
        rendering=true;try{
        double now=Time;float dt=(float)Math.Clamp(now-last,0,.1);double frameMs=(now-last)*1000;last=now;
        PumpPerformance(now);camera.Update(notes,dt,canvas.Width,canvas.Height);
        canvas.MakeCurrent();renderer.Resize(canvas.Width,canvas.Height,settings);PollPreview(now);now=Time;
        try{renderer.Render(notes,camera,settings,now,harmony.Snapshot);}
        catch(Exception e)when(previewFeed!=null){
            if(!renderer.RollbackVisuals())throw;
            renderer.RefreshCameraPresets(camera);PreviewResult("Visual update rolled back: "+e.Message,false);renderer.Render(notes,camera,settings,now,harmony.Snapshot);
        }
        surface.Visible=renderer.HasPresenter;
        if(screenshot!=null){Directory.CreateDirectory(Path.GetDirectoryName(screenshot)!);using var image=renderer.Capture();image.Save(screenshot,ImageFormat.Png);Notify($"Image saved: {screenshot}",8);screenshot=null;}
        if(smoke){if(double.IsNaN(smokeEpoch))smokeEpoch=Time;Smoke(Time-smokeEpoch,frameMs);}
        if(!renderer.HasPresenter)canvas.SwapBuffers();
        if(now-uiTick>.1){uiTick=now;UpdateStatus(now);}
        }finally{rendering=false;}
    }
    void PumpPerformance(double now)
    {
        if(midi.Queue.Overflowed){Panic();Notify(Program.UseMidiBroker?"MIDI subscription changed or lost data; local notes cleared. "+midi.InputStatus:"MIDI input exceeded the queue; all notes released. Reconnect if this repeats.",10);}
        while(midi.Queue.TryRead(out var p))if(p.Generation==midi.Generation)Message(p.Data,Math.Clamp(p.Time-start,0,now));
        if(demo)AdvanceDemo(now);
        if(playing&&song!=null){while(songIndex<song.Events.Count&&song.Events[songIndex].Time<=now-playStart){var e=song.Events[songIndex++];chase.Observe(e.Data);Message(e.Data,playStart+e.Time);}if(songIndex==song.Events.Count){playing=false;Panic();chase.Reset();songIndex=0;playStart=0;Notify("MIDI playback finished · F6 replays");}}
        notes.Step(now,(float)Math.Clamp(now-lastEngineTime,0,.1));lastEngineTime=now;
    }
    void Message(int data,double time)
    {
        notes.Message(data,time);
        harmony.Push(data,time);
        try{midi.Send(data);}catch(IOException e){Notify(e.Message,10);}
        if(recordingOn&&(data&255)is >=0x80 and <0xF0){
            recording.Add(new(Math.Max(0,time-recordStart),data));
            if(recording.Count>=1_000_000){Panic();recordingOn=false;unsavedTake=true;TryRecoverTake();recordButton.Text=unsavedTake?"Save unsaved MIDI…":"Record MIDI";Notify("Recording limit reached. Take retained; use Save unsaved MIDI if recovery failed.",20);}
        }
    }
    void AdvanceDemo(double now)
    {
        if(Program.Arguments.Contains("--harmony-demo")){AdvanceHarmonyDemo(now);return;}
        if(demoOff>0&&now>=demoOff){for(int n=21;n<=108;n++)Message(NoteEngine.Pack(0x8E,n,0),now);Message(NoteEngine.Pack(0xBE,64,0),now);demoOff=0;}
        if(now<demoNext)return;
        int[][] chords=[[45,52,57,60,64,71],[41,48,57,60,64,67],[48,55,59,62,67,74],[43,50,57,59,62,69]];
        var voicing=chords[(demoStep/4)%4];int i=demoStep%4;
        if(i==0){Message(NoteEngine.Pack(0xBE,64,127),now);foreach(int n in voicing.Take(3))Message(NoteEngine.Pack(0x9E,n,82),now);}
        Message(NoteEngine.Pack(0x9E,voicing[3+i%3],92+i*8),now);demoStep++;demoNext=now+.45;if(i==3)demoOff=now+.39;
    }
    static List<TimedMidi> HarmonyDemoEvents()
    {
        var events=new List<TimedMidi>();
        void Note(int n,double t,double duration){events.Add(new(t,NoteEngine.Pack(0x9E,n,95)));events.Add(new(t+duration,NoteEngine.Pack(0x8E,n,0)));}
        foreach(int n in new[]{50,53,57,60,64,67})Note(n,0,2);
        double time=2.25;
        for(int round=0;round<2;round++){
            Note(50,time,.75);time+=.85;
            foreach(int n in new[]{62,64,65,67,69,71,72,74}){Note(n,time,.18);time+=.23;}
        }
        Note(50,time,1);time+=1.1;
        foreach(int n in new[]{50,53,57,60,64,67})Note(n,time,4);
        return events.OrderBy(e=>e.Time).ToList();
    }
    void AdvanceHarmonyDemo(double now)
    {
        if(harmonyDemoStart<0)harmonyDemoStart=now;
        if(now-harmonyDemoStart>=16){Panic();harmonyDemoStart=now;harmonyDemoIndex=0;}
        while(harmonyDemoIndex<harmonyDemoEvents.Count&&harmonyDemoEvents[harmonyDemoIndex].Time<=now-harmonyDemoStart){var e=harmonyDemoEvents[harmonyDemoIndex++];Message(e.Data,harmonyDemoStart+e.Time);}
    }
    void ToggleDemo(){Panic();demo=!demo;demoStep=0;demoNext=Time;demoButton.Text=demo?"Stop demo":"Play demo";playing=false;}
    void Panic()
    {
        if(recordingOn)for(int c=0;c<16;c++){recording.Add(new(Time-recordStart,NoteEngine.Pack(0xB0+c,64,0)));recording.Add(new(Time-recordStart,NoteEngine.Pack(0xB0+c,120,0)));}
        notes.Panic();harmony.Reset();midi.Queue.Clear();keyboard.Clear();demoOff=0;
        Try(midi.ReleaseForwardedNotes);
    }
    void EmergencyPanic(){Panic();Try(midi.Silence);}
    void OpenSong(string path)=>Try(()=>{var loaded=MidiSong.Read(path);Panic();chase.Reset();demo=false;demoButton.Text="Play demo";song=loaded;songIndex=0;playStart=Time;playing=true;playButton.Text="Open another MIDI file…";Notify($"Playing {Path.GetFileName(path)} · F6 pauses",8);});
    void ToggleRecord()
    {
        if(!recordingOn&&!unsavedTake){recording.Clear();recordStart=Time;recordingOn=true;recordButton.Text="Stop and save MIDI…";Notify("Recording MIDI");return;}
        if(recordingOn){Panic();recordingOn=false;unsavedTake=true;}
        string? recovery=TryRecoverTake();recordButton.Text=unsavedTake?"Save unsaved MIDI…":"Record MIDI";
        using var dialog=new SaveFileDialog{Filter="MIDI music|*.mid",FileName=$"Arsenal-{DateTime.Now:yyyyMMdd-HHmmss}.mid"};
        if(dialog.ShowDialog()==DialogResult.OK)Try(()=>{MidiSong.Write(dialog.FileName,recording);unsavedTake=false;recordButton.Text="Record MIDI";Notify("MIDI recording saved");});
        else Notify(recovery!=null?$"Recording kept at {recovery}":"Take retained in memory. Select Save unsaved MIDI to choose another location.",15);
    }
    string RecoverRecording(){string path=Path.Combine(Program.DataRoot,$"Recovered-{DateTime.Now:yyyyMMdd-HHmmss-fff}.mid");MidiSong.Write(path,recording);return path;}
    string? TryRecoverTake(){try{string path=RecoverRecording();unsavedTake=false;return path;}catch(Exception e)when(e is IOException or UnauthorizedAccessException){Notify($"Recovery save failed: {e.Message}. The take is still in memory.",20);return null;}}
    void RefreshDevices()
    {
        if(closing||!Program.HardwareMidiEnabled)return;
        Try(()=>{
            var inputs=midi.EnumerateInputs();var outputs=midi.EnumerateOutputs();
            string signature=string.Join("|",inputs.Select(d=>$"{d.Id}:{d.Identity}"));
            if(input.Tag as string!=signature){
                bool initial=input.Items.Count==0;string wanted=settings.Input;
                if(initial&&wanted==""&&!File.Exists(settingsPath))wanted=inputs.FirstOrDefault(d=>d.Name.Contains("KeyLab")&&d.Name.Contains("MIDI"))?.Name??"";
                bool wasListening=midi.InputConnected;midi.ObserveInputs(inputs);
                var selected=Program.UseMidiBroker&&midi.RetainedInput is MidiEndpoint retained?
                    MidiEndpoint.Unique(inputs.Select(d=>d.Endpoint),retained.Identity):MidiEndpoint.Saved(inputs.Select(d=>d.Endpoint),settings.InputIdentity,wanted);
                refreshing=true;input.Items.Clear();input.Items.AddRange(inputs.Cast<object>().ToArray());input.SelectedIndex=Math.Max(0,inputs.FindIndex(d=>d.Id==selected?.Id));refreshing=false;input.Tag=signature;
                if(wasListening&&!midi.InputConnected){settings.InputPaused=true;Panic();Notify("MIDI device changed. Select it and Connect when ready.",10);}
                if(initial&&!settings.InputPaused&&input.SelectedItem is WindowsMidi.Device d&&d.Id>=0)SelectMidiInput(d,true);
            }
            string outSignature=string.Join("|",outputs.Select(d=>$"{d.Id}:{d.Identity}"));
            if(output.Tag as string!=outSignature){
                bool initial=output.Items.Count==0;midi.ObserveOutputs(outputs);
                var selected=MidiEndpoint.Saved(outputs.Select(d=>d.Endpoint),settings.OutputIdentity,settings.Output);
                refreshing=true;output.Items.Clear();output.Items.AddRange(outputs.Cast<object>().ToArray());output.SelectedIndex=Math.Max(0,outputs.FindIndex(d=>d.Id==selected?.Id));refreshing=false;output.Tag=outSignature;
                if(initial&&output.SelectedItem is WindowsMidi.Device d&&d.Id>=0)midi.OpenOutput(d);
                else if(midi.OutputNeedsReconnect)Notify("MIDI output changed. Reconnect output when ready.",10);
            }
        });refreshing=false;UpdateMidiUi();
    }
    void SelectMidiInput(WindowsMidi.Device device,bool startup=false)
    {
        settings.InputPaused=true;
        Try(()=>{
            // NoteEngine currently shares voices between sources. A connection change
            // clears the whole local performance, with targeted app-output release.
            Panic();midi.DisconnectInput();
            settings.Input=device.Id>=0?device.Name:"";settings.InputIdentity=device.Identity;
            if(startup)midi.ResumeInput(device);else midi.OpenInput(device);settings.InputPaused=device.Id<0;
            Notify(midi.InputStatus);
        });UpdateMidiUi();
    }
    void ToggleMidiInput()
    {
        if(midi.InputConnected){settings.InputPaused=true;Try(()=>{Panic();midi.DisconnectInput();Notify(midi.InputStatus);});UpdateMidiUi();}
        else if(input.SelectedItem is WindowsMidi.Device device&&device.Id>=0)SelectMidiInput(device);
    }
    void ReleaseMidiInput()
    {
        settings.InputPaused=true;
        Try(()=>{Panic();midi.DisconnectInput();midi.ReleaseInput();Notify("MIDI input released");});UpdateMidiUi();
    }
    void SelectMidiOutput()
    {
        if(output.SelectedItem is not WindowsMidi.Device device)return;
        Try(()=>{Panic();midi.OpenOutput(device);settings.Output=device.Id>=0?device.Name:"";settings.OutputIdentity=device.Identity;Notify(device.Id>=0?$"Output: {device.Name}":"Visualizer only");});
    }
    void UpdateMidiUi()
    {
        midiConnect.Text=midi.InputConnected?"Disconnect input":"Connect input";
        midiConnect.Enabled=Program.HardwareMidiEnabled&&(midi.InputConnected||input.SelectedItem is WindowsMidi.Device{Id:>=0});
        midiRelease.Enabled=Program.HardwareMidiEnabled&&midi.RetainedInput!=null;
        midiState.Text=Program.HardwareMidiEnabled?midi.InputStatus+(midi.OutputReleaseError is string error?$"\nOutput cleanup: {error}":""):"MIDI disabled for this session";
    }
    static readonly Keys[] PianoKeys=[Keys.Z,Keys.S,Keys.X,Keys.D,Keys.C,Keys.V,Keys.G,Keys.B,Keys.H,Keys.N,Keys.J,Keys.M,Keys.Oemcomma,Keys.L,Keys.OemPeriod,Keys.OemSemicolon,Keys.OemQuestion];
    void OnKeyDown(object? sender,KeyEventArgs e)
    {
        if(e.KeyCode==Keys.F11){ToggleFullscreen();e.Handled=true;return;}
        if(e.KeyCode==Keys.F1){sidebar.Visible=!sidebar.Visible;e.Handled=true;return;}
        if(e.KeyCode==Keys.Escape){if(fullscreen)ToggleFullscreen();demo=playing=false;demoButton.Text="Play demo";EmergencyPanic();e.Handled=true;return;}
        if(e.KeyCode==Keys.F12){screenshot=Path.Combine(Program.DataRoot,"Captures",$"{settings.Instrument}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");return;}
        if(e.KeyCode==Keys.F5){ToggleDemo();return;}
        if(e.KeyCode==Keys.F9&&previewFeed!=null){ReloadPreview();e.Handled=true;return;}
        if(e.KeyCode==Keys.F6&&song!=null){if(playing){double position=Time-playStart;playing=false;Panic();playStart=position;Notify("Playback paused");}else{Panic();playStart=Time-playStart;foreach(int data in chase.Restore())Message(data,Time);playing=true;Notify("Playback resumed");}return;}
        if(!canvas.ContainsFocus)return;
        if(e.KeyCode is Keys.Up or Keys.Down){ReleaseKeyboard();octave=Math.Clamp(octave+(e.KeyCode==Keys.Up?1:-1),-3,3);Notify($"Computer keyboard octave: {4+octave}");e.Handled=true;return;}
        if(e.KeyCode==Keys.Space){if(!keyboard.ContainsKey(Keys.Space)){keyboard[Keys.Space]=-1;Message(NoteEngine.Pack(0xBF,64,127),Time);}e.Handled=e.SuppressKeyPress=true;return;}
        int index=Array.IndexOf(PianoKeys,e.KeyCode);
        if(index>=0&&!keyboard.ContainsKey(e.KeyCode)){int note=60+index+octave*12;keyboard[e.KeyCode]=note;Message(NoteEngine.Pack(0x9F,note,100),Time);}
        if(index>=0)e.Handled=e.SuppressKeyPress=true;
    }
    void OnKeyUp(object? sender,KeyEventArgs e)
    {if(keyboard.Remove(e.KeyCode,out int note)){Message(note<0?NoteEngine.Pack(0xBF,64,0):NoteEngine.Pack(0x8F,note,0),Time);e.Handled=true;}}
    void ReleaseKeyboard(){foreach(int note in keyboard.Values)Message(note<0?NoteEngine.Pack(0xBF,64,0):NoteEngine.Pack(0x8F,note,0),Time);keyboard.Clear();}
    void ToggleFullscreen()
    {if(!fullscreen){restoreBounds=Bounds;WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(this).Bounds;header.Visible=sidebar.Visible=status.Visible=false;}else{FormBorderStyle=FormBorderStyle.Sizable;Bounds=restoreBounds;header.Visible=sidebar.Visible=status.Visible=true;}fullscreen=!fullscreen;canvas.Focus();}
    void UpdateStatus(double now)
    {
        SyncCameraUi();
        string[] names=["C","C♯","D","E♭","E","F","F♯","G","A♭","A","B♭","B"];
        var pitches=Enumerable.Range(0,88).Where(i=>notes.Notes[i].Held).Select(i=>(i+21)%12).Distinct().ToArray();
        chord.Text=renderer?.Chord is {Length:>0} chordName?chordName:pitches.Length>0?string.Join("  ",pitches.Select(i=>names[i])):InstrumentCatalog.Find(settings.Instrument).Name;
        var reading=harmony.Snapshot;
        if(settings.NashvilleNumbers&&reading.Numbers.Display.Length>0)chord.Text=reading.Chord.Name+"  ·  "+reading.Numbers.Display;
        numberReading.Text=!settings.NashvilleNumbers?"Numbers are off":reading.Numbers.Display.Length>0?reading.Numbers.Display+"  in "+reading.Numbers.Key:"Play a chord · "+settings.NashvilleKey;
        modeCaption.Text=reading.Status.StartsWith("Analysis unavailable")?reading.Status:reading.Mode.Name.Length>0?reading.Mode.Status+"  ·  "+reading.Mode.Name:reading.Chord.FullName;
        if(settings.NashvilleNumbers&&reading.Numbers.Display.Length>0)modeCaption.Text="Nashville · "+reading.Numbers.Key+(reading.Numbers.Key.EndsWith("minor")?reading.Numbers.Minor=="relative"?" · relative major":" · tonic = 1m":"");
        harmonyChord.ShowSnapshot(reading);harmonyMode.ShowSnapshot(reading);phraseTrail.ShowSnapshot(reading);
        string displayText=renderer?.OutputStatus.StartsWith("HDR")==true?renderer.GradingStatus:"SDR output · HDR controls apply when HDR is active";if(displayInfo.Text!=displayText)displayInfo.Text=displayText;
        string fps=renderer==null?"":$"{renderer.Width} × {renderer.Height} · {settings.Quality} · {renderer.Samples}× MSAA · {renderer.OutputStatus}";
        status.Text=now<noticeUntil?notice:$"{(previewFeed!=null?"LIVE PREVIEW   ·   ":"")}{fps}   ·   {midi.InputName}   ·   {notes.SoundingCount} voices{(notes.Pedal?"   ·   Sustain":"")}{(recordingOn?"   ·   RECORDING MIDI":"")}";
    }
    void Notify(string message,double seconds=5){notice=message;noticeUntil=Time+seconds;status.Text=message;}
    void Try(Action action){try{action();}catch(Exception e)when(e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or AggregateException){Notify(e.Message,15);}}
    void SmokeMinimized(double now)
    {
        if(Program.Arguments.Contains("--preview-benchmark"))return;
        if(now>4.4&&!minimizedStarted){minimizedStarted=true;minimizedFrames=renderer!.Frames;minimizedStrikes=notes.Strikes;WindowState=FormWindowState.Minimized;}
        if(now>6.4&&minimizedStarted&&!minimizedFinished){minimizedFinished=true;minimizedPumpWorked=notes.Strikes>minimizedStrikes&&renderer!.Frames==minimizedFrames;last=now;WindowState=FormWindowState.Normal;measureStart=now;}
    }
    void Smoke(double now,double ms)
    {
        if(Program.Arguments.Contains("--preview-benchmark")){BenchmarkGallery(now,ms);return;}
        if(now>9&&Program.Arguments.Contains("--simulate-present-loss")&&!testRecordingStarted){testRecordingStarted=true;recording.Clear();recordStart=Time;recordingOn=true;}
        if(now>11&&Program.Arguments.Contains("--simulate-present-loss")&&renderer!.HasPresenter)renderer.SimulatePresentationLoss();
        if(Program.Arguments.Contains("--resize-churn")&&resizeStep<40&&now>8+resizeStep*.25){
            resizeReceipts.Add(new{step=resizeStep,handles=Process.GetCurrentProcess().HandleCount,privateBytes=Process.GetCurrentProcess().PrivateMemorySize64,output=renderer!.CheckOutput()});
            int direction=resizeStep%2==0?1:-1;ClientSize=new Size(ClientSize.Width+direction*37,ClientSize.Height+direction*23);resizeStep++;
        }
        string dir=smokeDirectory??Path.Combine(Program.DataRoot,"smoke");
        void Capture(string name){using var image=renderer!.Capture();image.Save(Path.Combine(dir,name+".png"));}
        if(now>1&&!capturedHero){Capture("hero");CaptureMenu(Path.Combine(dir,"menu-instruments.png"));ShowPage("Scene");capturedHero=true;camera.Preset("Action");}
        if(now>2&&!capturedClose){Capture("action");CaptureMenu(Path.Combine(dir,"menu-scene.png"));ShowPage("Finishes");CaptureMenu(Path.Combine(dir,"menu-finishes.png"));ShowPage("Keyboard");CaptureMenu(Path.Combine(dir,"menu-keyboard.png"));ShowPage("MIDI");capturedClose=true;camera.Preset("Performance");}
        if(now>3&&!capturedPerformance){Capture("performance");CaptureMenu(Path.Combine(dir,"menu-midi.png"));ShowPage("Instruments");capturedPerformance=true;camera.Preset("Hero");}
        if(now>9.8&&!harmonyCaptured){harmonyCaptured=true;ShowPage("Harmony");CaptureMenu(Path.Combine(dir,"menu-harmony.png"));File.WriteAllText(Path.Combine(dir,"harmony-snapshot.json"),JsonSerializer.Serialize(harmony.Snapshot,new JsonSerializerOptions{WriteIndented=true}));measureStart=now;}
        if(now>10.5&&!harmonyDetailCaptured){harmonyDetailCaptured=true;pages["Harmony"].ScrollControlIntoView(phraseTrail);CaptureMenu(Path.Combine(dir,"menu-harmony-phrase.png"));pages["Harmony"].ScrollControlIntoView(harmonyChord);measureStart=now;}
        if(now>3.5&&!smokeResized){smokeResized=true;if(Program.Arguments.Contains("--fullscreen"))ToggleFullscreen();else ClientSize=new Size(ClientSize.Width-100,ClientSize.Height-60);}
        if(now>4&&!smokeRestored){smokeRestored=true;if(Program.Arguments.Contains("--fullscreen"))ToggleFullscreen();else ClientSize=new Size(ClientSize.Width+100,ClientSize.Height+60);measureStart=now;renderer!.CheckError();}
        if(Program.Arguments.Contains("--cycle")){
            if(cycleReceiptPending&&renderer!.Instrument==settings.Instrument&&now>9+(cycleStep-1)*2){Capture($"cycle-{cycleStep:00}-{settings.Instrument}");renderer.CheckError();int nonFinite=renderer.CheckFiniteHdr();cycleReceipts.Add(new{instrument=settings.Instrument,step=cycleStep,meshes=renderer.MeshCount,programs=renderer.ProgramCount,textures=renderer.TextureCount,hdrNonFinite=nonFinite,privateBytes=Process.GetCurrentProcess().PrivateMemorySize64});cycleReceiptPending=false;}
            if(cycleStep<InstrumentCatalog.All.Length*2&&now>8+cycleStep*2){instrumentCards[InstrumentCatalog.All[cycleStep%InstrumentCatalog.All.Length].Id].PerformClick();cycleStep++;cycleReceiptPending=true;measureStart=now;}
        }
        if(measureWidth!=renderer!.Width||measureHeight!=renderer.Height){measureWidth=renderer.Width;measureHeight=renderer.Height;frameTimes.Clear();renderer.ResetMeasurements();measureStart=now;}
        if(smokeRestored&&minimizedFinished&&now-measureStart>1)frameTimes.Add(ms);
        if(now<smokeSeconds)return;
        Capture("final");renderer!.CheckError();int hdrNonFinite=renderer.CheckFiniteHdr();settings.Save(settingsPath);
        var sorted=frameTimes.Order().ToArray();
        var result=new{gpu=renderer.Gpu,driver=renderer.Driver,width=renderer.Width,height=renderer.Height,dpi=DeviceDpi,samples=renderer.Samples,sourceHash=renderer.SourceHash,frames=renderer.Frames,measuredFrames=sorted.Length,
            hdrNonFinite,presentation=renderer.PresentationDiagnostics,outputValidation=renderer.CheckOutput(),sdrPresentation=renderer.ValidateSdrPresentation(dir),gpuTiming=renderer.GpuTiming,cycleReceipts,cycleStep,measuredSeconds=sorted.Sum()/1000,instrument=settings.Instrument,programs=renderer.ProgramCount,meshes=renderer.MeshCount,scriptMs=renderer.ScriptMs,meanFps=sorted.Length>0?1000/sorted.Average():0,p95Ms=sorted.Length>0?sorted[(int)((sorted.Length-1)*.95)]:0,worstMs=sorted.LastOrDefault(),missed16_7Percent=sorted.Length>0?100d*sorted.Count(x=>x>16.7)/sorted.Length:0,
            harmony=harmony.Timing,harmonyStatus=harmony.Snapshot.Status,totalStrikes=notes.Strikes,hardwareMidiEnabled=Program.HardwareMidiEnabled,midiPacketsReceived=midi.Received,midiNoteOnsReceived=midi.NoteOnsReceived,midiDriverCalls=midi.InputDriverCalls,input=midi.InputName,settingsReload=Settings.Load(settingsPath,out var warning).Instrument==settings.Instrument&&warning==null,resizeReceipts,recordingBeforeClose=recordingOn,recordedEvents=recording.Count,lastRecordedSeconds=recording.LastOrDefault().Time,
            cameraViews=new[]{capturedHero,capturedClose,capturedPerformance},resize=smokeResized&&smokeRestored,minimizedPumpWorked,executable=Environment.ProcessPath,workingDirectory=Environment.CurrentDirectory};
        File.WriteAllText(Path.Combine(dir,"verification.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));BeginInvoke(Close);smokeRestored=false;
    }
    void OnClosing(object? sender,FormClosingEventArgs e)
    {
        if(recordingOn){Panic();recordingOn=false;unsavedTake=true;}
        if(unsavedTake&&TryRecoverTake()==null){
            ToggleRecord();if(unsavedTake){e.Cancel=true;Notify("Close cancelled to preserve your unsaved MIDI take.",20);return;}
        }
        closing=true;poll.Stop();inputPump.Stop();Application.Idle-=OnIdle;
        if(saveAllowed)Try(()=>settings.Save(settingsPath));
    }
    void DisposeRuntime(){ready=false;galleryTimer.Stop();Cleanup.Run(galleryTimer.Dispose,()=>galleryWorker?.Dispose(),()=>previewFeed?.Dispose(),harmony.Dispose,midi.Dispose,()=>{if(renderer!=null){canvas.MakeCurrent();renderer.Dispose();renderer=null;}},poll.Dispose,inputPump.Dispose);}
}
