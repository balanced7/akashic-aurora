using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    // The same renderer produces the menu art and performance frames. This explicit
    // offline mode never opens MIDI and never writes the user's live settings.
    void ValidateCatalog()
    {
        if(Program.Arguments.Contains("--catalog-space")){ValidateSpaceCatalog();return;}
        canvas.MakeCurrent();saveAllowed=false;
        string root=Program.Option("--catalog-dir")??Path.Combine(Program.DataRoot,"catalog");Directory.CreateDirectory(root);
        var rows=new List<object>();double time=0;
        settings.Quality="Ultra";settings.Lighting="OLED stage";settings.Exposure=1.15f;settings.Glow=.16f;
        settings.Reflection=1;settings.NoteLight=1;settings.ColorRichness=1;settings.DisplayMode="SDR";
        settings.Motion=true;settings.KeyPatternStrength=1;settings.KeyPatternGlow=1;settings.KeyFlowSpeed=1;
        settings.UnderKey="off";settings.ScaleHighlight=false;settings.Lid=true;settings.Palette="Prism";
        void Frame(){time+=1.0/60;notes.Step(time,1/60f);camera.Update(notes,1/60f,renderer!.Width,renderer.Height);renderer.Render(notes,camera,settings,time,null,false);}
        void Start(string instrument,bool close){
            notes.Panic();settings.Instrument=instrument;camera.Preset("Hero");renderer!.ReloadScene(settings,camera);
            if(close){camera.Preset("Custom");settings.TargetX=0;settings.TargetY=0;settings.TargetZ=0;settings.Distance=32;settings.Yaw=.12f;settings.Elevation=.95f;settings.FieldOfView=32;camera.Configure(new());}
        }
        void Strike(){foreach(int n in new[]{48,55,60,64,67,72})notes.Message(NoteEngine.Pack(0x90,n,n==60?40:105),time);}
        void Capture(string name){
            renderer!.CheckError();int nonFinite=renderer.CheckFiniteHdr();if(nonFinite!=0)throw new InvalidDataException(name+" contains nonfinite HDR values");
            using var picture=renderer.Capture();picture.Save(Path.Combine(root,name+".png"),ImageFormat.Png);
            rows.Add(new{name,width=renderer.Width,height=renderer.Height,nonFinite,renderer.ProgramCount,renderer.MeshCount,renderer.SourceHash});
            File.WriteAllText(Path.Combine(root,"progress.json"),JsonSerializer.Serialize(rows));
        }
        if(Program.Arguments.Contains("--catalog-optics")){
            settings.Quality="High";settings.NoteLight=0;settings.KeyMist=1;settings.KeyOpticalDepth=1;
            renderer!.Resize(Program.Arguments.Contains("--optics-4k")?3840:1600,Program.Arguments.Contains("--optics-4k")?2160:900,settings);
            foreach(string look in new[]{"copper-prism","tidal-caustics","opal-vault"}){
                settings.KeyLook=look;settings.KeyPatternGlow=1;settings.KeyMist=1;settings.Motion=true;Start("glass-piano",true);
                settings.Distance=53;settings.Yaw=.12f;settings.Elevation=.9f;camera.Configure(new());
                for(int i=0;i<90;i++)Frame();Capture(look+"-overhead");
                string atlas=Path.Combine(root,look);Directory.CreateDirectory(atlas);renderer.ValidateKeyOptics(atlas);
                settings.Yaw=1.1f;settings.Elevation=.19f;settings.Distance=48;settings.TargetY=.4f;camera.Configure(new());
                for(int i=0;i<12;i++)Frame();Capture(look+"-low");
                for(int i=0;i<120;i++)Frame();Capture(look+"-motion");
                settings.Motion=false;Frame();Capture(look+"-paused-a");Frame();Capture(look+"-paused-b");
                settings.KeyPatternGlow=0;Frame();Capture(look+"-zero-glow");
                settings.KeyMist=0;Frame();Capture(look+"-zero-glow-no-mist");
                settings.KeyPatternGlow=1;Frame();Capture(look+"-no-mist");
                settings.KeyMist=1;settings.Motion=true;Frame();Strike();for(int i=0;i<5;i++)Frame();Capture(look+"-playing");
                GL.Finish();renderer.ResetGpuTiming();for(int i=0;i<120;i++)Frame();GL.Finish();Frame();
                rows.Add(new{benchmark=look,renderer.Gpu,renderer.GpuTiming,renderer.KeyOpticsDiagnostics,settings.Quality});
            }
            settings.KeyLook="original";Frame();Capture("original-after-optics");
            File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{hardwareMidiEnabled=Program.HardwareMidiEnabled,rows},new JsonSerializerOptions{WriteIndented=true}));Close();return;
        }
        renderer!.Resize(564,300,settings);
        foreach(var item in InstrumentCatalog.All){settings.KeyLook="original";Start(item.Id,false);Strike();for(int i=0;i<45;i++)Frame();Capture("instrument-"+item.Id);}
        foreach(var look in KeyboardLooks.All){settings.KeyLook=look.Id;Start("glass-piano",true);for(int i=0;i<90;i++)Frame();Capture("key-"+look.Id);Strike();for(int i=0;i<6;i++)Frame();Capture("playing-"+look.Id);}
        settings.KeyLook="original";settings.ScaleHighlight=true;settings.ScaleChoice="dorian";settings.ScaleTonic=2;
        foreach(string style in KeyboardLooks.ScaleStyles){settings.ScaleStyle=style;Start("glass-piano",true);for(int i=0;i<30;i++)Frame();Capture("scale-"+style);}
        settings.ScaleHighlight=false;settings.UnderKey="both";
        foreach(string glyphs in new[]{"runes","clockwork","ogham","zodiac"}){
            settings.RuneSet=glyphs;Start("glass-piano",true);
            // Glyphs sit in the vertical crystal slip, below the key fronts.
            settings.TargetX=0;settings.TargetY=-.95f;settings.TargetZ=3.5f;settings.Distance=10;settings.Yaw=0;settings.Elevation=.12f;
            foreach(int pitch in new[]{60,61,64,66,67,70})notes.Message(NoteEngine.Pack(0x90,pitch,100),time);
            for(int i=0;i<30;i++)Frame();Capture("rune-"+glyphs);
        }
        settings.UnderKey="off";settings.KeyLook="original";ApplySpaceLook(true);Start("glass-piano",false);
        for(int i=0;i<45;i++)Frame();Capture("space-observatory");
        settings.Soundboard="wood";settings.BodyFlow="off";
        if(Program.Arguments.Contains("--catalog-benchmark")){
            settings.UnderKey="off";renderer.Resize(3840,2160,settings);
            foreach(string look in new[]{"original","jade-river","amethyst-plasma","patina-currents","engraved-resonance"}){
                settings.KeyLook=look;Start("glass-piano",true);Strike();for(int i=0;i<24;i++)Frame();
                GL.Finish();renderer.ResetGpuTiming();for(int i=0;i<120;i++)Frame();GL.Finish();Frame();
                Capture("4k-"+look);rows.Add(new{benchmark=look,renderer.Gpu,renderer.GpuTiming,settings.Quality,settings.KeyLook});
            }
        }
        if(Program.Arguments.Contains("--catalog-motion")){
            settings.UnderKey="both";settings.RuneSet="runes";settings.KeyLook="jade-river";renderer.Resize(1200,675,settings);Start("glass-piano",true);
            string motion=Path.Combine(root,"motion");Directory.CreateDirectory(motion);
            for(int i=0;i<480;i++){if(i%60==0){notes.Panic();foreach(int n in new[]{48+i/60,60+i/60,67+i/60})notes.Message(NoteEngine.Pack(0x90,n,95),time);}Frame();if(i%2==0){using var image=renderer.Capture();image.Save(Path.Combine(motion,$"{i/2:0000}.png"),ImageFormat.Png);}}
        }
        var runtimeSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Graphics.SceneAsset.Text("instruments.js")))).ToLowerInvariant();
        File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{hardwareMidiEnabled=Program.HardwareMidiEnabled,runtimeSha256,rows},new JsonSerializerOptions{WriteIndented=true}));Close();
    }
}
