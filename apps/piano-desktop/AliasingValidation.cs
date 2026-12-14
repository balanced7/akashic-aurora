using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    void ValidateAliasing(string root)
    {
        var result=renderer!.ValidateEdgeResolve();
        File.WriteAllText(Path.Combine(root,"aliasing-verification.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
        if(!result.Passed)throw new InvalidDataException("Edge resolve failed; see aliasing-verification.json");
    }
    void ValidateZoom(string root)
    {
        int w=2011,h=1171;
        if(Program.Option("--capture-size") is string size){var xy=size.Split('x');w=int.Parse(xy[0]);h=int.Parse(xy[1]);}
        settings.Instrument=Program.Option("--instrument")??"glass-piano";
        settings.Motion=false;settings.View="Custom";settings.Follow=false;
        settings.Yaw=.045f;settings.Elevation=.52f;settings.TargetX=0;settings.TargetY=-2;settings.TargetZ=-18;
        settings.LensShift=0;settings.FieldOfView=32;settings.Distance=84;
        renderer!.Resize(w,h,settings);renderer.ReloadScene(settings,camera);notes.Panic();
        if(Program.Arguments.Contains("--notes"))foreach(int pitch in new[]{45,52,57,60,64,71})notes.Message(NoteEngine.Pack(0x90,pitch,100),0);
        var rows=new List<object>();int count=Program.Arguments.Contains("--zoom-motion")?60:7;
        for(int i=0;i<count;i++){
            settings.Distance=Program.Arguments.Contains("--zoom-motion")?82+i*.07f:72+i*6;
            camera.Update(notes,1/60f,w,h);notes.Step(1,1/60f);renderer.Render(notes,camera,settings,1,null,false);GL.Finish();
            string name=$"zoom-{i:000}";
            using(var picture=renderer.Capture())picture.Save(Path.Combine(root,name+".png"),ImageFormat.Png);
            if(i==count/2)rows.Add(renderer.CaptureHdrReference(Path.Combine(root,name)));
        }
        int measuredFrames=int.TryParse(Program.Option("--measure-frames"),out int frames)?Math.Clamp(frames,120,5000):120;
        renderer.ResetMeasurements();for(int f=0;f<measuredFrames+20;f++){
            renderer.Render(notes,camera,settings,1,null,false);GL.Finish();if(f==19)renderer.ResetMeasurements();
        }
        renderer.CheckError();File.WriteAllText(Path.Combine(root,"zoom-verification.json"),JsonSerializer.Serialize(new{settings,w,h,count,samples=renderer.Samples,rows,nonFinite=renderer.CheckFiniteHdr(),gpu=renderer.GpuTiming},new JsonSerializerOptions{WriteIndented=true}));
    }
}
