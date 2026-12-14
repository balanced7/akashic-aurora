using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
using System.Text.Json;
if(MidiBrokerChecks.IsChild(args))return MidiBrokerChecks.RunChild(args);
var tests=new List<(string,Action)>();
void Test(string name,Action body)=>tests.Add((name,body));
void Assert(bool result,string why="Assertion failed"){if(!result)throw new Exception(why);}
void Throws(Action action){try{action();}catch(Exception){return;}throw new Exception("Expected rejection");}
NoteEngine Engine()=>new();
void Send(NoteEngine n,int cmd,int key,int value,double t=0)=>n.Message(NoteEngine.Pack(cmd,key,value),t);
string temp=Path.Combine(Path.GetTempPath(),"ArsenalPianoTests-"+Guid.NewGuid());Directory.CreateDirectory(temp);
Test("shared camera extraction retains legacy composition across 2304 fits",EngineExtractionChecks.Run);
SceneContractChecks.Register(Test);
Test("sky and body choices survive restart without moving camera or MIDI",()=>{var path=Path.Combine(temp,"sky.json");var original=new Settings{Soundboard="observatory",SpaceBrightness=1.2f,SpaceDepth=.7f,SpaceStars=1.4f,SpaceClouds=.8f,SpaceSpeed=.65f,BodyFlow="veins",BodyGlow=.85f,View="Custom",Yaw=1.2f,Input="controller"};original.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s==original);});
Test("old settings keep spruce and clear glass",()=>{var s=JsonSerializer.Deserialize<Settings>("{\"Version\":1,\"KeyLook\":\"copper-prism\"}")!;s.Validate();Assert(s.Soundboard=="wood"&&s.BodyFlow=="off"&&s.KeyLook=="copper-prism");});
Test("sky controls clamp and invalid choices fall back",()=>{var s=new Settings{Soundboard="missing",BodyFlow="missing",SpaceDepth=-1,SpaceBrightness=50,SpaceStars=-20,SpaceClouds=100,SpaceSpeed=100,BodyGlow=-2};s.Validate();Assert(s.Soundboard=="wood"&&s.BodyFlow=="off"&&s.SpaceDepth==0&&s.SpaceBrightness==2&&s.SpaceStars==0&&s.SpaceClouds==2&&s.SpaceSpeed==2&&s.BodyGlow==0);});
Test("nonfinite sky settings preserve the previous file",()=>{var path=Path.Combine(temp,"sky-stable.json");new Settings().Save(path);string before=File.ReadAllText(path);foreach(var s in new[]{new Settings{SpaceBrightness=float.NaN},new Settings{SpaceDepth=float.PositiveInfinity},new Settings{SpaceStars=float.NaN},new Settings{SpaceClouds=float.NaN},new Settings{SpaceSpeed=float.NaN},new Settings{BodyGlow=float.NaN}})Throws(()=>s.Save(path));Assert(File.ReadAllText(path)==before);});
MidiLifecycleChecks.Register(Test);
MidiOwnerChecks.Register(Test);
MidiBrokerChecks.Register(Test);
Test("88 keys span the original 52 white keys",()=>{Assert(NoteEngine.KeyX(21)==-25.5f);Assert(NoteEngine.KeyX(108)==25.5f);Assert(Math.Abs(NoteEngine.KeyX(61)+2.1f)<.0001f);});
Test("note-on zero is note-off",()=>{var n=Engine();Send(n,0x90,60,100);Send(n,0x90,60,0,.1);Assert(!n.Notes[39].Held&&!n.Notes[39].Sounding);});
Test("same pitch on independent channels",()=>{var n=Engine();Send(n,0x90,60,100);Send(n,0x91,60,80);Send(n,0x80,60,0,.1);Assert(n.Notes[39].Held);Send(n,0x81,60,0,.2);Assert(!n.Notes[39].Sounding);});
Test("sustain belongs to its channel",()=>{var n=Engine();Send(n,0xB0,64,127);Send(n,0x90,60,100);Send(n,0x91,64,100);Send(n,0x80,60,0,.1);Send(n,0x81,64,0,.1);Assert(n.Notes[39].Sounding&&!n.Notes[43].Sounding);Send(n,0xB0,64,0,.2);Assert(!n.Notes[39].Sounding);});
Test("all-notes-off respects pedal; all-sound-off silences",()=>{var n=Engine();Send(n,0xB0,64,127);Send(n,0x90,60,100);Send(n,0xB0,123,0,.1);Assert(n.Notes[39].Sounding&&!n.Notes[39].Held);Send(n,0xB0,120,0,.2);Assert(!n.Notes[39].Sounding);});
Test("controller reset drops sustained notes but keeps fingers",()=>{var n=Engine();Send(n,0xB0,64,127);Send(n,0x90,60,100);Send(n,0x90,64,100);Send(n,0x80,60,0,.1);Send(n,0xB0,121,0,.2);Assert(!n.Notes[39].Sounding&&n.Notes[43].Sounding&&!n.Pedal);});
Test("sub-frame tap retains an observable strike",()=>{var n=Engine();Send(n,0x90,60,127,0);Send(n,0x80,60,0,.003);n.Step(.016,.016f);Assert(n.Strikes==1&&n.Notes[39].Level>.2f);});
Test("release reaches exact rest",()=>{var n=Engine();Send(n,0x90,60,100);n.Step(.1,.1f);Send(n,0x80,60,0,.1);n.Step(.45,.1f);Assert(n.Notes[39].Level==0&&n.Notes[39].Amplitude==0);});
Test("retrigger retains prior energy",()=>{var n=Engine();Send(n,0x90,60,127);n.Step(.2,.1f);float before=n.Notes[39].Level;Send(n,0x90,60,35,.2);n.Step(.2,0);Assert(n.Notes[39].Level>=before-.001f);});
Test("long pedal holds visible floor",()=>{var n=Engine();Send(n,0x90,60,100);Send(n,0xB0,64,127);Send(n,0x80,60,0,.1);n.Step(30,.1f);Assert(n.Notes[39].Level>.15f&&n.Notes[39].Amplitude>0);});
Test("bass vibrates more broadly than treble",()=>{var n=Engine();Send(n,0x90,21,100);Send(n,0x90,108,100);n.Step(.1,.1f);Assert(n.Notes[0].Amplitude>n.Notes[87].Amplitude*5);});
Test("panic clears every owner and pedal",()=>{var n=Engine();for(int c=0;c<16;c++){Send(n,0x90+c,60,100);Send(n,0xB0+c,64,127);}n.Panic();n.Step(1,.1f);Assert(n.SoundingCount==0&&!n.Pedal&&n.Notes.All(x=>x.Level==0));});
Test("queue overflow is observable and recoverable",()=>{var q=new MidiQueue(2);q.Enqueue(new(1,0,1));q.Enqueue(new(2,0,1));q.Enqueue(new(3,0,1));Assert(q.Overflowed);q.Clear();Assert(!q.TryRead(out _));q.Enqueue(new(4,1,2));Assert(q.TryRead(out var p)&&p.Generation==2);});
Test("concurrent queue never loses accepted packets",()=>{var q=new MidiQueue(20000);Parallel.For(0,10000,i=>q.Enqueue(new(i,i,1)));var seen=new HashSet<int>();while(q.TryRead(out var p))seen.Add(p.Data);Assert(seen.Count==10000&&!q.Overflowed);});
Test("settings roundtrip and clamp",()=>{var path=Path.Combine(temp,"settings.json");new Settings{Palette="Ember",Exposure=5,Follow=true}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.Palette=="Ember"&&s.Exposure==2.5f&&s.Follow);});
Test("native optical settings survive restart and reject nonfinite values",()=>{var path=Path.Combine(temp,"optics.json");new Settings{KeyLook="copper-prism",KeyMist=1.7f,KeyOpticalDepth=.7f}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.KeyLook=="copper-prism"&&s.KeyMist==1.7f&&s.KeyOpticalDepth==.7f);string before=File.ReadAllText(path);Throws(()=>new Settings{KeyMist=float.NaN}.Save(path));Throws(()=>new Settings{KeyOpticalDepth=float.PositiveInfinity}.Save(path));Assert(before==File.ReadAllText(path));s.KeyMist=9;s.KeyOpticalDepth=-1;s.Validate();Assert(s.KeyMist==3&&s.KeyOpticalDepth==0);});
Test("keyboard finish, rune and scale choices survive restart",()=>{var path=Path.Combine(temp,"keyboard.json");new Settings{KeyLook="patina-currents",KeyFlowSpeed=.7f,KeyPatternGlow=1.4f,KeyPatternStrength=.6f,UnderKey="both",RuneSet="ogham",ScaleHighlight=true,ScaleChoice="harmonic-minor",ScaleTonic=8,ScaleStyle="opal"}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.KeyLook=="patina-currents"&&s.KeyFlowSpeed==.7f&&s.KeyPatternGlow==1.4f&&s.KeyPatternStrength==.6f&&s.UnderKey=="both"&&s.RuneSet=="ogham"&&s.ScaleHighlight&&s.ScaleChoice=="harmonic-minor"&&s.ScaleTonic==8&&s.ScaleStyle=="opal");});
Test("invalid keyboard choices fall back without changing HDR or MIDI",()=>{var s=new Settings{KeyLook="missing",UnderKey="missing",RuneSet="missing",ScaleStyle="missing",ScaleChoice="missing",ScaleTonic=99,KeyFlowSpeed=99,KeyPatternGlow=-1,KeyPatternStrength=99,Input="test controller",PeakNits=3234,AutomaticPeak=false};s.Validate();Assert(s.KeyLook=="original"&&s.UnderKey=="off"&&s.RuneSet=="runes"&&s.ScaleStyle=="piping"&&s.ScaleChoice=="Auto"&&s.ScaleTonic==11&&s.KeyFlowSpeed==2&&s.KeyPatternGlow==0&&s.KeyPatternStrength==1&&s.Input=="test controller"&&s.PeakNits==3234&&!s.AutomaticPeak);});
Test("nonfinite keyboard controls cannot replace saved settings",()=>{var path=Path.Combine(temp,"keyboard-stable.json");new Settings().Save(path);string before=File.ReadAllText(path);foreach(var s in new[]{new Settings{KeyFlowSpeed=float.NaN},new Settings{KeyPatternGlow=float.PositiveInfinity},new Settings{KeyPatternStrength=float.NegativeInfinity}})Throws(()=>s.Save(path));Assert(File.ReadAllText(path)==before);});
Test("corrupt settings preserved",()=>{var path=Path.Combine(temp,"bad.json");File.WriteAllText(path,"broken");Settings.Load(path,out var warning);Assert(warning!=null&&File.ReadAllText(path)=="broken");});
Test("future settings schema rejected without rewrite",()=>{var path=Path.Combine(temp,"future.json");File.WriteAllText(path,"{\"Version\":42}");Settings.Load(path,out var warning);Assert(warning!=null&&File.ReadAllText(path).Contains("42"));});
Test("invalid settings cannot replace saved file",()=>{var path=Path.Combine(temp,"stable.json");new Settings().Save(path);string before=File.ReadAllText(path);Throws(()=>new Settings{Exposure=float.NaN}.Save(path));Assert(File.ReadAllText(path)==before);});
Test("MIDI recording roundtrip",()=>{var path=Path.Combine(temp,"record.mid");TimedMidi[] events=[new(0,NoteEngine.Pack(0x90,60,100)),new(.75,NoteEngine.Pack(0x80,60,0)),new(1,NoteEngine.Pack(0xC0,12,0))];MidiSong.Write(path,events);var song=MidiSong.Read(path);Assert(song.Events.Count==3&&Math.Abs(song.Events[1].Time-.75)<.00001&&song.Events[2].Data==events[2].Data);});
Test("MIDI system realtime must never corrupt an SMF",()=>{var path=Path.Combine(temp,"clock.mid");Throws(()=>MidiSong.Write(path,[new(0,0xF8)]));});
Test("failed MIDI validation preserves existing take",()=>{var path=Path.Combine(temp,"existing.mid");MidiSong.Write(path,[new(0,NoteEngine.Pack(0x90,60,90))]);var before=File.ReadAllBytes(path);Throws(()=>MidiSong.Write(path,[new(0,0xFE)]));Assert(File.ReadAllBytes(path).SequenceEqual(before));});
Test("failed MIDI target preserves take for another destination",()=>{TimedMidi[] take=[new(0,NoteEngine.Pack(0x90,60,90)),new(1,NoteEngine.Pack(0x80,60,0))];Throws(()=>MidiSong.Write(temp,take));var path=Path.Combine(temp,"retry.mid");MidiSong.Write(path,take);Assert(MidiSong.Read(path).Events.Count==2);});
Test("resume restores held notes and program",()=>{var c=new MidiChase();c.Observe(NoteEngine.Pack(0xC0,12,0));c.Observe(NoteEngine.Pack(0x90,60,100));var messages=c.Restore().ToArray();Assert(messages.Contains(NoteEngine.Pack(0xC0,12,0)));var n=Engine();foreach(int m in messages)n.Message(m,2);Assert(n.Notes[39].Held&&n.Notes[39].Sounding);});
Test("resume restores pedal-held notes with fingers released",()=>{var c=new MidiChase();foreach(int m in new[]{NoteEngine.Pack(0xB0,64,127),NoteEngine.Pack(0x90,60,100),NoteEngine.Pack(0x80,60,0)})c.Observe(m);var n=Engine();foreach(int m in c.Restore())n.Message(m,2);Assert(n.Pedal&&!n.Notes[39].Held&&n.Notes[39].Sounding);Send(n,0xB0,64,0,3);Assert(!n.Notes[39].Sounding);});
Test("resume forgets released sounds after controller reset",()=>{var c=new MidiChase();foreach(int m in new[]{NoteEngine.Pack(0xB0,64,127),NoteEngine.Pack(0x90,60,100),NoteEngine.Pack(0x80,60,0),NoteEngine.Pack(0xB0,121,0)})c.Observe(m);var n=Engine();foreach(int m in c.Restore())n.Message(m,2);Assert(!n.Pedal&&!n.Notes[39].Sounding);});
Test("truncated MIDI rejected",()=>{var path=Path.Combine(temp,"short.mid");File.WriteAllBytes(path,"MThd"u8.ToArray());Throws(()=>MidiSong.Read(path));});
Test("tempo map across tracks uses musical time",()=>{
    var path=Path.Combine(temp,"tempo.mid");byte[] bytes=[77,84,104,100,0,0,0,6,0,1,0,2,1,224,77,84,114,107,0,0,0,12,0,255,81,3,15,66,64,0,255,47,0,0,77,84,114,107,0,0,0,13,0,144,60,100,131,96,128,60,0,0,255,47,0];
    // First track is 11 bytes; no padding belongs between chunks.
    bytes[21]=11;bytes=bytes.Where((_,i)=>i!=33).ToArray();File.WriteAllBytes(path,bytes);var s=MidiSong.Read(path);Assert(Math.Abs(s.Events[1].Time-1)<1e-6);
});
Test("same-clock strikes retain distinct identities",()=>{var n=Engine();Send(n,0x90,60,100,1);long first=n.Notes[39].StrikeId;Send(n,0x90,60,80,1);Assert(n.Notes[39].StrikeId>first);n.Step(2,.1f);Assert(n.Notes[39].StrikeId==first+1);});
Test("collection settings survive restart",()=>{var path=Path.Combine(temp,"collection.json");new Settings{Instrument="solstice",Lighting="Aurora",Reflection=1.8f,NoteLight=.7f,Canopy="halo",Motion=false}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.Instrument=="solstice"&&s.Lighting=="Aurora"&&s.Canopy=="halo"&&!s.Motion&&s.Reflection==1.8f&&s.NoteLight==.7f);});
Test("old preview settings acquire safe collection defaults",()=>{var path=Path.Combine(temp,"old.json");File.WriteAllText(path,"{\"Version\":1,\"Palette\":\"Ember\",\"Input\":\"my keyboard\"}");var s=Settings.Load(path,out var warning);Assert(warning==null&&s.Instrument=="glass-piano"&&s.Lighting=="OLED stage"&&s.Input=="my keyboard"&&s.Palette=="Ember");});
Test("explicit lighting survives the new OLED default",()=>{foreach(string lighting in new[]{"Studio","Aurora","Ember","Nocturne","OLED stage"}){var path=Path.Combine(temp,"light.json");new Settings{Lighting=lighting}.Save(path);Assert(Settings.Load(path,out _).Lighting==lighting);}});
Test("unknown collection choices fall back",()=>{var s=new Settings{Instrument="missing",Lighting="missing",Canopy="missing",Reflection=99,NoteLight=-1};s.Validate();Assert(s.Instrument=="glass-piano"&&s.Lighting=="Studio"&&s.Canopy=="ribbons"&&s.Reflection==3&&s.NoteLight==0);});
Test("HDR preferences persist and old files acquire quality defaults",()=>{var path=Path.Combine(temp,"hdr.json");new Settings{Quality="Reference",DisplayMode="SDR",PaperWhite=160,PeakNits=600}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.Quality=="Reference"&&s.DisplayMode=="SDR"&&s.PaperWhite==160&&s.PeakNits==600);File.WriteAllText(path,"{\"Version\":1}");s=Settings.Load(path,out warning);Assert(warning==null&&s.Quality=="Ultra"&&s.DisplayMode=="Auto HDR");});
Test("HDR keeps low peak OLED body brightness while reserving highlights",()=>{foreach(var (peak,white)in new[]{(240f,180f),(400f,203f),(1000f,203f)}){var g=HdrGrading.Resolve(new Settings(),peak);Assert(g.PaperWhite==white&&g.PeakNits==peak&&g.UsesReportedPeak);Assert(g.HeadroomStops>=.415f);}var manual=HdrGrading.Resolve(new Settings{AdaptivePaperWhite=false},240);Assert(manual.PaperWhite==203);foreach(float peak in new[]{80f,90,120,160,240,400,1000}){var g=HdrGrading.Resolve(new Settings{PaperWhite=120},peak);Assert(g.PaperWhite<=Math.Min(120,peak)&&g.PaperWhite>=80&&g.HeadroomStops>=0);}});
Test("HDR uses a bounded manual fallback for missing metadata",()=>{foreach(float? peak in new float?[]{null,0,float.NaN,float.PositiveInfinity}){var g=HdrGrading.Resolve(new Settings{PeakNits=600},peak);Assert(g.PeakNits==600&&g.PaperWhite==203&&!g.UsesReportedPeak);}Assert(HdrGrading.Resolve(new Settings{AutomaticPeak=false,PeakNits=400},240).PeakNits==400);});
Test("Color grading settings persist and reject nonfinite richness",()=>{var path=Path.Combine(temp,"color.json");new Settings{AdaptivePaperWhite=false,ColorRichness=.75f,PeakNits=240}.Save(path);var s=Settings.Load(path,out var w);Assert(w==null&&!s.AdaptivePaperWhite&&s.ColorRichness==.75f&&s.PeakNits==240);Throws(()=>new Settings{ColorRichness=float.NaN}.Validate());});
Test("HDR settings reject nonfinite values and bound calibration",()=>{Throws(()=>new Settings{PaperWhite=float.NaN}.Validate());Throws(()=>new Settings{PeakNits=float.PositiveInfinity}.Validate());var s=new Settings{Quality="missing",DisplayMode="force",PaperWhite=10000,PeakNits=-1};s.Validate();Assert(s.Quality=="High"&&s.DisplayMode=="Auto HDR"&&s.PaperWhite==400&&s.PeakNits==80);});
Test("follow camera keeps a pedal-held phrase after fingers lift",()=>{
    var s=new Settings{Follow=true};var c=new Camera(s);c.Preset("Performance");var n=Engine();Send(n,0xB0,64,127);Send(n,0x90,96,100);
    var control=new Camera(new Settings());control.Preset("Performance");var fingers=Engine();Send(fingers,0x90,96,100);
    for(int i=0;i<180;i++)c.Update(n,1/60f,1114,762);
    Send(n,0x80,96,0);for(int i=0;i<180;i++)c.Update(n,1/60f,1114,762);
    for(int i=0;i<360;i++)control.Update(fingers,1/60f,1114,762);
    Assert((c.Eye-control.Eye).Length<.001f,"camera abandoned sustained phrase");
});
Test("follow camera notices a tap released between frames",()=>{
    var s=new Settings{Follow=true};var c=new Camera(s);c.Preset("Performance");var n=Engine();c.Update(n,0,1114,762);float before=c.Eye.X;
    Send(n,0x90,96,100);Send(n,0x80,96,0,.003);for(int i=0;i<60;i++)c.Update(n,1/60f,1114,762);
    Assert(c.Eye.X>before+4,"sub-frame tap did not steer");
});
Test("static camera presets stop follow",()=>{var s=new Settings{Follow=true};var c=new Camera(s);c.Preset("Hero");Assert(!s.Follow,"Hero still follows");});
Test("dynamic camera mode survives settings reload",()=>{var path=Path.Combine(temp,"dynamic.json");new Settings{View="Dynamic",Follow=true}.Save(path);Assert(Settings.Load(path,out _).View=="Dynamic");});
void CameraFrames(Camera c,NoteEngine n,int frames=600,int w=1114,int h=762,int fps=60){for(int i=0;i<frames;i++){n.Step(n.Time+1.0/fps,1f/fps);c.Update(n,1f/fps,w,h);}}
OpenTK.Mathematics.Vector3 Project(Camera c,float x,float y,float z){var p=OpenTK.Mathematics.Vector4.TransformRow(new OpenTK.Mathematics.Vector4(x,y,z,1),c.View*c.Projection);return p.Xyz/p.W;}
Test("follow frames register extremes and keyboard fronts at every aspect",()=>{
    foreach(var (w,h) in new[]{(640,360),(1114,762),(3840,2160),(720,1280)})foreach(int[] pitches in new[]{new[]{21},new[]{108},new[]{21,108},new[]{36,40,43},new[]{84,88,91}}){
        var s=new Settings();var c=new Camera(s);c.Preset("Dynamic");var n=Engine();foreach(int m in pitches)Send(n,0x90,m,100);CameraFrames(c,n,600,w,h);
        foreach(int m in pitches)foreach(float z in new[]{-3.1f,3.1f})foreach(float edge in new[]{-.5f,.5f}){var p=Project(c,NoteEngine.KeyX(m)+edge,0,z);Assert(Math.Abs(p.X)<.95f&&Math.Abs(p.Y)<.95f&&p.Z is >-1 and <1,$"{w}x{h} pitch {m} projected to {p}");}
    }
});
Test("phrase spread drives zoom and silence keeps the composition",()=>{
    var s=new Settings();var c=new Camera(s);c.Preset("Performance");var n=Engine();Send(n,0x90,60,100);CameraFrames(c,n);float narrow=(c.Eye-c.Target).Length;
    Send(n,0x90,21,100,n.Time);Send(n,0x90,108,100,n.Time);CameraFrames(c,n);Assert((c.Eye-c.Target).Length>narrow*1.8,"wide chord did not zoom out");
    n.Panic();var before=c.Eye;CameraFrames(c,n);Assert((before-c.Eye).Length<.001f,"silence recentered");
});
Test("dynamic moves gently while performance stays steady",()=>{
    foreach(string mode in new[]{"Dynamic","Performance"}){var c=new Camera(new Settings());c.Preset(mode);var n=Engine();c.Update(n,0,1114,762);var before=c.Eye;CameraFrames(c,n,120);float moved=(c.Eye-before).Length;Assert(mode=="Dynamic"?moved is >.2f and <6:moved<.001f,$"{mode}: {moved}");}
});
Test("manual takeover keeps projection and persists the exact composition",()=>{
    foreach(string gesture in new[]{"orbit","pan","zoom","follow off"}){
        var s=new Settings();var c=new Camera(s);c.Preset("Dynamic");var n=Engine();Send(n,0x90,91,100);CameraFrames(c,n,630,720,1280);
        var before=Project(c,20,0,3.1f);if(gesture=="orbit")c.Orbit(0,0);else if(gesture=="pan")c.Pan(0,0);else if(gesture=="zoom")c.Zoom(0);else c.SetFollow(false);
        c.Update(n,0,720,1280);Assert(s.View=="Custom"&&!s.Follow&&(Project(c,20,0,3.1f)-before).Length<.0001f,gesture+" jumped");
        var path=Path.Combine(temp,"takeover.json");s.Save(path);var restored=new Camera(Settings.Load(path,out _));restored.Configure(new());restored.Update(n,0,720,1280);Assert((Project(restored,20,0,3.1f)-before).Length<.0001f,"custom reload jumped");
        var eye=c.Eye;CameraFrames(c,n,120,720,1280);Assert((eye-c.Eye).Length<.0001f,"custom still moving");c.SetFollow(true);Assert(s.View=="Dynamic"&&s.Follow,"Follow forgot Dynamic");
    }
});
Test("recent phrase expires on engine time after minimization",()=>{
    var c=new Camera(new Settings());c.Preset("Performance");var n=Engine();Send(n,0x90,21,100,0);Send(n,0x80,21,0,.003);n.Step(30,.016f);Send(n,0x90,96,100,30);CameraFrames(c,n);
    Assert(c.Target.X>10&&c.FramedSpan<30,"stale bass kept the frame wide");
});
Test("same-clock retrigger and channel sustain steer independently",()=>{
    var c=new Camera(new Settings());c.Preset("Performance");var n=Engine();Send(n,0xB0,64,127);Send(n,0x90,21,100);Send(n,0x80,21,0);Send(n,0x91,108,100);Send(n,0x81,108,0);CameraFrames(c,n);
    Assert(c.Target.X< -10,"another channel's released treble kept following");Send(n,0x91,108,80,n.Time);Send(n,0x91,108,110,n.Time);CameraFrames(c,n);Assert(c.FramedSpan>55,"sustained bass plus treble not framed");
});
Test("follow easing is consistent across refresh rates",()=>{
    var eyes=new List<OpenTK.Mathematics.Vector3>();foreach(int fps in new[]{30,60,144}){var c=new Camera(new Settings());c.Preset("Performance");var n=Engine();Send(n,0x90,96,100);CameraFrames(c,n,fps*3,1114,762,fps);eyes.Add(c.Eye);}Assert(eyes.All(e=>(e-eyes[0]).Length<.05f));
});
Test("multiple manual events between frames accumulate",()=>{
    foreach(string gesture in new[]{"orbit","pan","zoom"}){
        var a=new Camera(new Settings());var b=new Camera(new Settings());var n=Engine();var nb=Engine();Send(n,0x90,60,100);Send(nb,0x90,60,100);a.Preset("Dynamic");b.Preset("Dynamic");CameraFrames(a,n,630);CameraFrames(b,nb,630);
        void Move(Camera c,float amount){if(gesture=="orbit")c.Orbit(amount,0);else if(gesture=="pan")c.Pan(amount,0);else c.Zoom(amount);}
        Move(a,10);Move(a,10);Move(b,20);a.Update(n,0,1114,762);b.Update(n,0,1114,762);Assert((a.Eye-b.Eye).Length<.0001f,gesture+" lost an event");
    }
});
Test("tracking startup and visual refresh keep camera mode",()=>{
    var s=new Settings{View="Dynamic",Follow=true};var c=new Camera(s);c.Configure(new());var n=Engine();Send(n,0x90,84,100);CameraFrames(c,n,120);var eye=c.Eye;var projection=c.Projection;c.UpdatePresets(new());c.Update(n,0,1114,762);Assert(c.Eye==eye&&c.Projection==projection&&s.View=="Dynamic"&&s.Follow);
    c.Configure(new());Assert(s.View=="Dynamic"&&s.Follow);var legacy=new Settings{Follow=true,View="Hero"};new Camera(legacy).Configure(new());Assert(legacy.View=="Performance"&&legacy.Follow);
});
Test("custom instrument camera preserves lens on reload",()=>{var path=Path.Combine(temp,"lens.json");new Settings{Instrument="keylab88mk3",View="Custom",FieldOfView=23,Yaw=-.5f,Distance=110}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.FieldOfView==23&&s.View=="Custom"&&s.Distance==110);});
Test("first camera gesture preserves preset framing",()=>{foreach(var preset in new[]{"Hero","Overhead"})foreach(var gesture in new[]{"orbit","pan","zoom"}){var s=new Settings();var c=new Camera(s);c.Preset(preset);c.Update(Engine(),0,1114,762);var before=c.Eye;if(gesture=="orbit")c.Orbit(0,0);else if(gesture=="pan")c.Pan(0,0);else c.Zoom(0);c.Update(Engine(),0,1114,762);Assert((before-c.Eye).Length<.001f,preset+" "+gesture+" changed framing");}});
Test("authored portrait framing preserves landscape and first custom gesture",()=>{
    var s=new Settings{Instrument="astral-reliquary"};var c=new Camera(s);var pose=new CameraPose{From=[56,39,86],Target=[0,10,-16],Fov=37};
    c.Configure(new(){["hero"]=pose});c.Update(Engine(),0,3840,2160);var landscape=c.Eye;c.Update(Engine(),0,720,1280);var oldPortrait=c.Eye;
    pose.FitAspect=1.1f;c.Configure(new(){["hero"]=pose});c.Update(Engine(),0,3840,2160);Assert((landscape-c.Eye).Length<.001f,"landscape changed");
    c.Update(Engine(),0,720,1280);var portrait=c.Eye;Assert((portrait-new OpenTK.Mathematics.Vector3(0,10,-16)).Length<(oldPortrait-new OpenTK.Mathematics.Vector3(0,10,-16)).Length*.7f,"portrait did not improve");
    foreach(string gesture in new[]{"orbit","pan","zoom"}){c.Preset("Hero");c.Update(Engine(),0,720,1280);if(gesture=="orbit")c.Orbit(0,0);else if(gesture=="pan")c.Pan(0,0);else c.Zoom(0);c.Update(Engine(),0,720,1280);Assert((portrait-c.Eye).Length<.001f,"first "+gesture+" jumped");}
});
Test("harmony preferences roundtrip and old profiles default safely",()=>{var path=Path.Combine(temp,"harmony.json");new Settings{ChordBoundary="Pedal",ModeTonic=2,HarmonyKey="D minor"}.Save(path);var s=Settings.Load(path,out var warning);Assert(warning==null&&s.ChordBoundary=="Pedal"&&s.ModeTonic==2&&s.HarmonyKey=="D minor");File.WriteAllText(path,"{\"Version\":1,\"Input\":\"KeyLab\"}");s=Settings.Load(path,out warning);Assert(warning==null&&s.ChordBoundary=="Notes"&&s.ModeTonic==-1&&s.HarmonyKey=="Auto"&&s.Input=="KeyLab");});
Test("harmony preferences reject unknown choices",()=>{var s=new Settings{ChordBoundary="broken",ModeTonic=12,HarmonyKey="G galaxy"};s.Validate();Assert(s.ChordBoundary=="Notes"&&s.ModeTonic==-1&&s.HarmonyKey=="Auto");});
Test("dynamic director changes angle substantially during a musical passage",()=>{
    var c=new Camera(new Settings{Motion=false});c.Preset("Dynamic");var n=Engine();Send(n,0x90,60,100);Send(n,0x90,72,100);
    var yaw=new List<float>();var elevation=new List<float>();
    for(int i=0;i<60*45;i++){CameraFrames(c,n,1);var v=(c.Eye-c.Target).Normalized();yaw.Add(MathF.Atan2(v.X,v.Z));elevation.Add(MathF.Asin(v.Y));}
    Assert(yaw.Max()-yaw.Min()>.5f,"no shoulder-to-shoulder angle change");Assert(elevation.Max()-elevation.Min()>.2f,"no elevated shot");
});
Test("ordinary phrase width drives a visible dolly at the same director phase",()=>{
    var distances=new List<float>();foreach(int[] keys in new[]{new[]{60,72},new[]{36,60,72,84}}){var c=new Camera(new Settings());c.Preset("Dynamic");var n=Engine();foreach(int m in keys)Send(n,0x90,m,100);CameraFrames(c,n,360);distances.Add((c.Eye-c.Target).Length);}
    Assert(distances[1]>distances[0]*1.4f,"octave and two-hand phrases have effectively the same zoom: "+string.Join(", ",distances));
});
Test("fresh notes remain visible on every director transition and resize frame",()=>{
    foreach(string mode in new[]{"Performance","Dynamic"}){
        var c=new Camera(new Settings());c.Preset(mode);var n=Engine();int[] keys=[60,67];foreach(int m in keys)Send(n,0x90,m,100);
        for(int f=0;f<60*30;f++){
            if(f==420){keys=[21,60,67,108];foreach(int m in keys)Send(n,0x90,m,100,n.Time);}
            if(f==840){n.Panic();keys=[96,108];foreach(int m in keys)Send(n,0x90,m,100,n.Time);}
            var (w,h)=((f/240)%4) switch{0=>(1920,1080),1=>(480,1440),2=>(3840,720),_=>(853,479)};
            CameraFrames(c,n,1,w,h);
            foreach(int m in keys)foreach(float edge in new[]{-.6f,.6f})foreach(float y in new[]{0f,1.7f})foreach(float z in new[]{-4f,4f}){
                var p=OpenTK.Mathematics.Vector4.TransformRow(new OpenTK.Mathematics.Vector4(NoteEngine.KeyX(m)+edge,y,z,1),c.View*c.Projection);
                Assert(float.IsFinite(p.W)&&p.W>0&&Math.Abs(p.X/p.W)<.95f&&Math.Abs(p.Y/p.W)<.95f&&p.Z/p.W is >-1 and <1,$"{mode} frame {f}, {w}x{h}, pitch {m}: {p}");
            }
        }
    }
});
Test("remembered follow mode survives Custom reload and rejects invalid modes",()=>{
    var s=new Settings();var c=new Camera(s);c.Preset("Dynamic");c.Update(Engine(),0,1920,1080);c.Orbit(10,0);
    var path=Path.Combine(temp,"resume-camera.json");s.Save(path);var loaded=Settings.Load(path,out _);var restored=new Camera(loaded);restored.Configure(new());restored.SetFollow(true);Assert(loaded.View=="Dynamic"&&loaded.Follow);
    loaded.View="Custom";loaded.FollowMode="invalid";loaded.Validate();Assert(loaded.FollowMode=="Performance");
});
Test("dynamic timing and practical dolly agree across refresh rates",()=>{
    var eyes=new List<OpenTK.Mathematics.Vector3>();foreach(int fps in new[]{30,60,144}){
        var c=new Camera(new Settings());c.Preset("Dynamic");var n=Engine();Send(n,0x90,60,100);Send(n,0x90,72,100);
        CameraFrames(c,n,fps*6,1920,1080,fps);Send(n,0x90,36,100,n.Time);Send(n,0x90,84,100,n.Time);
        CameraFrames(c,n,fps*9,1920,1080,fps);eyes.Add(c.Eye);
    }
    Assert(eyes.All(e=>(e-eyes[0]).Length<.12f),"frame rate changed the musical camera: "+string.Join(", ",eyes));
});
Test("very narrow portrait takeover retains its effective distance on save",()=>{
    var s=new Settings();var c=new Camera(s);c.Preset("Dynamic");var n=Engine();Send(n,0x90,21,100);Send(n,0x90,108,100);CameraFrames(c,n,120,240,1920);
    var eye=c.Eye;c.Zoom(0);c.Update(n,0,240,1920);Assert((c.Eye-eye).Length<.001f);var path=Path.Combine(temp,"portrait-camera.json");s.Save(path);
    var restored=new Camera(Settings.Load(path,out _));restored.Configure(new());restored.Update(n,0,240,1920);Assert((restored.Eye-eye).Length<.001f,"saved camera distance was clamped");
});
Test("stalled director resumes without fast-forwarding and expires stale taps",()=>{
    var c=new Camera(new Settings());c.Preset("Dynamic");var n=Engine();Send(n,0x90,21,100);Send(n,0x80,21,0,.003);CameraFrames(c,n,60);var eye=c.Eye;
    n.Step(60,.1f);c.Update(n,60,1114,762);Assert((c.Eye-eye).Length<2,"director fast-forwarded through shots");
    Send(n,0x90,96,100,60);CameraFrames(c,n,600);Assert(c.Target.X>10&&c.FramedSpan<20,"expired bass remained framed");
});
string PackageFixture(string root,string revision){
    var files=new Dictionary<string,string>{{"instruments.js","runtime"},{"fullscreen.vert","vertex"},{"post.frag","fragment"},{"collection.test.json.gz","baked"}};
    string Sha(byte[] bytes)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    files["collection.catalog.json"]=JsonSerializer.Serialize(new{bundleSha256=Sha("runtime"u8.ToArray()),instruments=new[]{new{id="test"}}});
    string directory=Path.Combine(root,"revisions",revision);Directory.CreateDirectory(directory);var hashes=new Dictionary<string,string>();
    foreach(var (name,value) in files){byte[] bytes=System.Text.Encoding.UTF8.GetBytes(value);File.WriteAllBytes(Path.Combine(directory,name),bytes);hashes[name]=Sha(bytes);}
    return JsonSerializer.Serialize(new VisualPackage.Manifest(1,revision,hashes));
}
Test("preview packages reject incomplete or escaped assets and retain immutable bytes",()=>{
    string root=Path.Combine(temp,"package"),json=PackageFixture(root,"one");var package=VisualPackage.Read(root,json);
    File.WriteAllText(Path.Combine(root,"revisions","one","post.frag"),"modified");Assert(package.Text("post.frag")=="fragment");Throws(()=>VisualPackage.Read(root,json));
    Throws(()=>VisualPackage.Read(root,json.Replace("\"one\"","\"../outside\"")));Throws(()=>VisualPackage.Read(root,json.Replace("post.frag","../post.frag")));
    json=PackageFixture(root,"two");File.Delete(Path.Combine(root,"revisions","two","collection.test.json.gz"));Throws(()=>VisualPackage.Read(root,json));
});
Test("preview feed survives incomplete status, retries locked assets, and accepts later revisions",()=>{
    string root=Path.Combine(temp,"feed"),json=PackageFixture(root,"one"),current=Path.Combine(root,"current.json"),status=Path.Combine(root,"build-status.json");
    File.WriteAllText(current,json);File.WriteAllText(status,"{}");
    using var feed=new Arsenal.Piano.Platform.PreviewFeed(root);
    Arsenal.Piano.Platform.PreviewFeed.Update Await(Func<Arsenal.Piano.Platform.PreviewFeed.Update,bool> condition){
        var watch=System.Diagnostics.Stopwatch.StartNew();while(watch.ElapsedMilliseconds<5000){var update=feed.Take();if(update!=null&&condition(update))return update;Thread.Sleep(10);}throw new Exception("Feed did not recover: "+feed.Message);
    }
    Assert(Await(u=>u.Package!=null).Package!.Revision=="one");
    json=PackageFixture(root,"two");using(var locked=new FileStream(Path.Combine(root,"revisions","two","post.frag"),FileMode.Open,FileAccess.Read,FileShare.None)){
        File.WriteAllText(status,"{broken");File.WriteAllText(current,json);Await(u=>u.Package==null);
    }
    Assert(Await(u=>u.Package!=null).Package!.Revision=="two");
    File.WriteAllText(status,"{\"message\":12}");File.WriteAllText(current,PackageFixture(root,"three"));Assert(Await(u=>u.Package!=null).Package!.Revision=="three");
    feed.Retry();Assert(Await(u=>u.Package!=null).Package!.Revision=="three");
    File.WriteAllText(status,new string('x',65537));File.WriteAllText(current,new string('x',65537));Thread.Sleep(650);
    File.WriteAllText(current,PackageFixture(root,"four"));Assert(Await(u=>u.Package!=null).Package!.Revision=="four");
});
Test("shader sketches preserve Unicode and uncompiled edits",()=>{var sketch=new ShaderSketch(1,"shader","// glowing runes Ω\ninvalid draft","valid running shader","{}","plasma-field",["tanh-tonemap"],new(){{"Speed",85}});var restored=ShaderSketch.Parse(JsonSerializer.Serialize(sketch));Assert(restored.Editor==sketch.Editor&&restored.Running==sketch.Running&&restored.Dials["Speed"]==85&&restored.Chain.SequenceEqual(sketch.Chain));});
Test("malformed shader sketches cannot become partial drafts",()=>{Throws(()=>ShaderSketch.Parse("{\"version\":1,\"mode\":\"shader\"}"));var valid=new ShaderSketch(1,"shader","","","","plasma-field",[],new());Throws(()=>ShaderSketch.Parse(JsonSerializer.Serialize(valid with{Version=2})));Throws(()=>ShaderSketch.Parse(JsonSerializer.Serialize(valid with{Mode="script"})));Throws(()=>ShaderSketch.Parse(JsonSerializer.Serialize(valid with{Chain=new string[33]})));});
Test("Nashville context survives restart and rejects unsupported keys",()=>{
    var s=new Settings{NashvilleNumbers=true,NashvilleKey="Bb minor",NashvilleMinor="relative"};string path=Path.Combine(temp,"numbers.json");s.Save(path);
    var restored=Settings.Load(path,out var warning);Assert(warning==null&&restored.NashvilleNumbers&&restored.NashvilleKey=="Bb minor"&&restored.NashvilleMinor=="relative");
    restored.NashvilleKey="Auto";restored.NashvilleMinor="unknown";restored.Validate();Assert(restored.NashvilleKey=="C major"&&restored.NashvilleMinor=="tonic");
    var old=JsonSerializer.Deserialize<Settings>("{\"Version\":1}")!;Assert(!old.NashvilleNumbers&&old.NashvilleKey=="C major");
});
int failed=0;foreach(var (name,body) in tests){try{body();Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+": "+e.Message);}}
Console.WriteLine($"{tests.Count-failed}/{tests.Count} passed");Directory.Delete(temp,true);return failed==0?0:1;
