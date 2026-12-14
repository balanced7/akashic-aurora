using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
using OpenTK.Mathematics;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    // Compare actual black-key pixels, both at rest and under a held note.
    // This catches depth/face/alpha failures that a pitch-class mask test cannot.
    void ValidateScaleGuides(string root)
    {
        settings.Instrument="glass-piano";settings.Motion=false;settings.Follow=false;settings.View="Custom";
        settings.Yaw=.12f;settings.Elevation=.95f;settings.Distance=32;settings.FieldOfView=32;settings.LensShift=0;
        settings.TargetX=settings.TargetY=settings.TargetZ=0;settings.ScaleChoice="ionian";settings.ScaleStyle="piping";
        renderer!.Resize(1281,721,settings);renderer.ReloadScene(settings,camera);
        var results=new List<object>();
        foreach(string look in new[]{"original","jade-river"})foreach(int tonic in new[]{1,3,6,8,10})foreach(bool held in new[]{false,true}){
            settings.KeyLook=look;settings.ScaleTonic=tonic;int midi=60+tonic;notes.Panic();
            if(held)notes.Message(NoteEngine.Pack(0x90,midi,100),0);
            notes.Step(1,.1f);camera.Update(notes,1/60f,1281,721);
            settings.ScaleHighlight=false;renderer.Render(notes,camera,settings,1,null,false);
            using var off=renderer.Capture();
            settings.ScaleHighlight=true;renderer.Render(notes,camera,settings,1,null,false);
            using var on=renderer.Capture();
            float y=.529f-notes.Notes[midi-21].Dip*.25f;
            var clip=Vector4.TransformRow(new Vector4(NoteEngine.KeyX(midi),y,.22f,1),camera.View*camera.Projection);
            int x=(int)((clip.X/clip.W*.5f+.5f)*on.Width),py=(int)((.5f-clip.Y/clip.W*.5f)*on.Height),changed=0;
            if(x<20||x>=on.Width-20||py<25||py>=on.Height-25)throw new InvalidDataException("Scale marker is outside the validation view.");
            for(int dy=-25;dy<=25;dy++)for(int dx=-20;dx<=20;dx++){
                var a=off.GetPixel(x+dx,py+dy);var b=on.GetPixel(x+dx,py+dy);
                if(Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)))>=3)changed++;
            }
            if(changed<8)throw new InvalidDataException($"Black-key marker disappeared: {look}, {midi}, held={held}, pixels={changed}");
            on.Save(Path.Combine(root,$"scale-{look}-{tonic}-{(held?"held":"rest")}.png"),ImageFormat.Png);
            renderer.CheckError();results.Add(new{look,tonic,held,changed,nonFinite=renderer.CheckFiniteHdr()});
        }
        File.WriteAllText(Path.Combine(root,"scale-verification.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
    }
}
