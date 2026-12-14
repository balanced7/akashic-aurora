using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    void ValidateLighting(string root)
    {
        var receipts=new List<object>();settings.Motion=false;settings.Follow=false;settings.Quality="Ultra";
        int w=1440,h=1000;
        if(Program.Option("--capture-size") is string dimensions){var xy=dimensions.Split('x');w=Math.Clamp(int.Parse(xy[0]),320,3840);h=Math.Clamp(int.Parse(xy[1]),240,2160);}
        settings.AutomaticPeak=false;settings.PeakNits=240;
        string original=JsonSerializer.Serialize(settings);
        if(Program.Option("--live-preview") is string feed){
            var package=VisualPackage.Read(feed,File.ReadAllText(Path.Combine(feed,"current.json")));
            renderer!.Resize(w,h,settings);renderer.ReloadScene(settings,camera);camera.Update(notes,0,w,h);
            renderer.ReloadVisuals(package,notes,camera,settings,0,harmony.Snapshot);
        }
        foreach(string view in Program.Option("--lighting-view") is string selectedView?new[]{selectedView}:new[]{"Custom","Hero","Action","Overhead"}){
            if(view!="Custom")camera.Preset(view);
            renderer!.Resize(w,h,settings);renderer.ReloadScene(settings,camera);
            foreach(string pass in Program.Option("--lighting-pass") is string selectedPass?new[]{selectedPass}:Program.Arguments.Contains("--source-isolation")?new[]{"all","direct","environment","diffuse","specular","key","fill","rim","no-coat"}:new[]{"all","direct","environment","no-coat"}){
                renderer.LightingPass=pass;notes.Panic();
                if(Program.Arguments.Contains("--notes"))foreach(int n in new[]{53,56,63,68})notes.Message(NoteEngine.Pack(0x90,n,100),0);
                for(int f=0;f<=120;f++){
                    double t=f/60.0;notes.Step(t,1/60f);camera.Update(notes,1/60f,w,h);renderer.Render(notes,camera,settings,t,null,false);
                    // This offscreen test has no Present to pace submission.
                    // Finish prevents queuing a whole run before timestamps land.
                    OpenTK.Graphics.OpenGL4.GL.Finish();
                }
                string label=view+"-"+pass;
                using(var picture=renderer.Capture())picture.Save(Path.Combine(root,label+".png"),ImageFormat.Png);
                var output=renderer.CaptureHdrReference(Path.Combine(root,label));
                float? sdrReference=float.TryParse(Program.Option("--sdr-white"),out float white)?Math.Clamp(white,80,1000):null;
                var sdrOutput=Program.Arguments.Contains("--paired-output")?renderer.CaptureHdrReference(Path.Combine(root,label+"-sdr-output"),false,sdrReference):null;
                renderer.CheckError();receipts.Add(new{view,pass,output,sdrOutput,nonFinite=renderer.CheckFiniteHdr(),gpu=renderer.GpuTiming});
            }
        }
        renderer!.LightingPass="all";
        File.WriteAllText(Path.Combine(root,"lighting-verification.json"),JsonSerializer.Serialize(new{originalSettings=JsonSerializer.Deserialize<JsonElement>(original),receipts},new JsonSerializerOptions{WriteIndented=true}));
    }
}
