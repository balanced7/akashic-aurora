using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    // Deliberately offscreen: evaluates exact physical pixel grids independently
    // of desktop size. Separate fullscreen smoke runs verify the real 4K HWND.
    void ValidateVisuals()
    {
        canvas.MakeCurrent();var receipts=new List<object>();string root=Path.Combine(Program.DataRoot,"matrix");Directory.CreateDirectory(root);
        if(Program.Arguments.Contains("--aliasing-check")){ValidateAliasing(root);Close();return;}
        if(Program.Arguments.Contains("--scale-check")){ValidateScaleGuides(root);Close();return;}
        if(Program.Arguments.Contains("--zoom-check")){ValidateZoom(root);Close();return;}
        if(Program.Arguments.Contains("--bloom-check")){File.WriteAllText(Path.Combine(root,"bloom-verification.json"),JsonSerializer.Serialize(renderer!.ValidateBloomOutput()));Close();return;}
        if(Program.Arguments.Contains("--camera-check")){ValidateCameras(root);Close();return;}
        if(Program.Arguments.Contains("--color-check")){ValidateColors(root);Close();return;}
        if(Program.Arguments.Contains("--lighting-check")){ValidateLighting(root);Close();return;}
        if(Program.Arguments.Contains("--live-preview-check")){ValidateLivePreview(root);Close();return;}
        if(Program.Arguments.Contains("--harmony-switch-probe")){ValidateHarmonySwitches(root);Close();return;}
        if(Program.Arguments.Contains("--theme-probe")){ValidateThemeStates(root);Close();return;}
        if(Program.Arguments.Contains("--motion")){ValidateMotion(root);Close();return;}
        string[] instruments=Program.Option("--instrument") is string instrument?[instrument]:["glass-piano","concert-grand","upright","solstice"];
        (int,int)[] sizes=[(640,360),(853,479),(1114,762),(1920,1080),(2560,1440),(3840,2160),(720,1280)];
        foreach(string id in instruments)foreach(var (w,h)in sizes)foreach(string quality in new[]{"High","Ultra","Reference"}){
            settings.Instrument=id;settings.Quality=quality;settings.View="Hero";settings.Motion=false;camera.Preset("Hero");
            renderer!.Resize(w,h,settings);renderer.ReloadScene(settings,camera);notes.Panic();
            foreach(int n in new[]{45,52,57,60,64,71})notes.Message(NoteEngine.Pack(0x90,n,100),0);
            for(int frame=0;frame<=12;frame++){double t=frame/60.0;notes.Step(t,1/60f);camera.Update(notes,1/60f,w,h);renderer.Render(notes,camera,settings,t);}
            string name=$"{id}-{w}x{h}-{quality}";using(var picture=renderer.Capture())picture.Save(Path.Combine(root,name+".png"),ImageFormat.Png);
            renderer.CheckError();receipts.Add(new{id,width=w,height=h,quality,sceneWidth=renderer.SceneWidth,sceneHeight=renderer.SceneHeight,nonFinite=renderer.CheckFiniteHdr()});
            File.WriteAllText(Path.Combine(root,"progress.json"),JsonSerializer.Serialize(receipts));
        }
        File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{kind="offscreen physical pixel matrix",receipts},new JsonSerializerOptions{WriteIndented=true}));Close();
    }
    void ValidateHarmonySwitches(string root)
    {
        var receipts=new List<object>();settings.Quality="Ultra";notes.Panic();harmony.Reset();recording.Clear();recordStart=Time;recordingOn=true;
        void Send(int status,int a,int b)=>Message(NoteEngine.Pack(status,a,b),Time);
        void Frame(){double time=Time;notes.Step(time,1/60f);camera.Update(notes,1/60f,853,479);var snapshot=harmony.Snapshot;renderer!.Render(notes,camera,settings,time,snapshot);if(renderer.Chord!=snapshot.Chord.Name)throw new InvalidOperationException("Scene did not consume the cached harmony.");}
        renderer!.Resize(853,479,settings);
        Send(0x90,60,100);Send(0x90,64,100);Send(0x90,67,100);Send(0xB0,64,127);Send(0x80,64,0);Send(0x80,67,0);
        double deadline=Time+4;while(harmony.Snapshot.Chord.Name!="C"){if(Time>deadline)throw new TimeoutException("Harmony did not read sustained C.");Frame();Thread.Sleep(5);}
        foreach(var instrument in InstrumentCatalog.All){
            SelectInstrument(instrument.Id);renderer.ReloadScene(settings,camera);for(int i=0;i<12;i++)Frame();
            if(notes.SoundingCount!=3||!notes.Notes[39].Held||!notes.Pedal||!recordingOn||renderer.Chord!="C")throw new InvalidOperationException("Instrument switch interrupted notes, recording or harmony.");
            renderer.CheckError();receipts.Add(new{instrument.Id,chord=renderer.Chord,notes.SoundingCount,notes.Pedal,recordingOn,nonFinite=renderer.CheckFiniteHdr()});
        }
        Send(0x80,60,0);Send(0xB0,64,0);deadline=Time+4;while(harmony.Snapshot.Sounding.Length>0){if(Time>deadline)throw new TimeoutException("Harmony did not release.");Frame();Thread.Sleep(5);}
        notes.Step(Time,.1f);if(notes.SoundingCount!=0)throw new InvalidOperationException("Switching left a stuck voice.");
        recordingOn=false;string path=Path.Combine(root,"harmony-switching.mid");MidiSong.Write(path,recording);if(MidiSong.Read(path).Events.Count!=recording.Count)throw new InvalidDataException("Recorded MIDI did not roundtrip.");
        File.WriteAllText(Path.Combine(root,"harmony-switching.json"),JsonSerializer.Serialize(new{receipts,recordedEvents=recording.Count,stuckVoices=notes.SoundingCount,harmony=harmony.Timing},new JsonSerializerOptions{WriteIndented=true}));
    }
    void ValidateThemeStates(string root){
        var receipts=new List<object>();double time=0;settings.Quality="Ultra";settings.Motion=false;notes.Panic();
        recording.Clear();recordStart=0;recordingOn=true;
        void Send(int status,int a,int b)=>Message(NoteEngine.Pack(status,a,b),time);
        void Frames(int count){for(int f=0;f<count;f++){time+=1.0/60;notes.Step(time,1/60f);camera.Update(notes,1/60f,853,479);renderer!.Render(notes,camera,settings,time);}}
        void Picture(string name){using var p=renderer!.Capture();p.Save(Path.Combine(root,name+".png"),ImageFormat.Png);}
        Send(0x90,60,100);Send(0x90,64,100);Send(0x90,67,100);Send(0xB0,64,127);Send(0x80,64,0);Send(0x80,67,0);
        foreach(string id in new[]{"neon-archive","astral-reliquary","neon-archive","astral-reliquary"}){
            SelectInstrument(id);renderer!.Resize(853,479,settings);renderer.ReloadScene(settings,camera);Frames(60);
            if(notes.SoundingCount!=3||!notes.Notes[39].Held||!notes.Pedal||!recordingOn)throw new InvalidOperationException("Instrument switch interrupted held/pedal notes or recording.");
            renderer.CheckError();receipts.Add(new{id,notes.SoundingCount,notes.Pedal,recordingOn,nonFinite=renderer.CheckFiniteHdr()});Picture(id+"-sustained");
        }
        Send(0x80,60,0);Send(0xB0,64,0);Frames(600);
        if(notes.SoundingCount!=0)throw new InvalidOperationException("Theme switching left a stuck voice.");
        recordingOn=false;string midiPath=Path.Combine(root,"switching.mid");MidiSong.Write(midiPath,recording);
        if(MidiSong.Read(midiPath).Events.Count!=recording.Count)throw new InvalidOperationException("Switching recording did not roundtrip.");
        foreach(string id in new[]{"neon-archive","astral-reliquary"}){
            SelectInstrument(id);renderer!.ReloadScene(settings,camera);Frames(60);Picture(id+"-quiet");
            for(int n=21;n<=108;n++)Send(0x90,n,127);Frames(60);Picture(id+"-dense");renderer.CheckError();renderer.CheckFiniteHdr();
            for(int n=21;n<=108;n++)Send(0x80,n,0);Frames(600);
        }
        File.WriteAllText(Path.Combine(root,"theme-states.json"),JsonSerializer.Serialize(new{receipts,recordedEvents=recording.Count,stuckVoices=notes.SoundingCount,quality=settings.Quality,width=853,height=479},new JsonSerializerOptions{WriteIndented=true}));
    }
    void ValidateMotion(string root){
        settings.Instrument=Program.Option("--instrument")??"glass-piano";settings.Quality="Ultra";settings.Motion=true;camera.Preset("Hero");
        renderer!.Resize(1114,762,settings);renderer.ReloadScene(settings,camera);notes.Panic();
        string dir=Path.Combine(root,"motion");Directory.CreateDirectory(dir);
        for(int frame=0;frame<180;frame++){
            double time=frame/60.0;if(frame%30==0)foreach(int n in new[]{45,52,57,60,64,71})notes.Message(NoteEngine.Pack(0x90,n,100),time);
            if(frame%30==22)foreach(int n in new[]{45,52,57,60,64,71})notes.Message(NoteEngine.Pack(0x80,n,0),time);
            notes.Step(time,1/60f);camera.Update(notes,1/60f,1114,762);if(frame>0)camera.Orbit(.18f,0);renderer.Render(notes,camera,settings,time);
            using var image=renderer.Capture();image.Save(Path.Combine(dir,$"{frame:0000}.png"),ImageFormat.Png);
        }
        renderer.CheckError();File.WriteAllText(Path.Combine(dir,"verification.json"),JsonSerializer.Serialize(new{frames=180,width=1114,height=762,settings.Instrument,settings.Quality,nonFinite=renderer.CheckFiniteHdr()}));
    }
}
