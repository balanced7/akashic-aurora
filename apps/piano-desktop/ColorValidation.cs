using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    void ValidateColors(string root)
    {
        string feed=Program.Option("--live-preview")??throw new InvalidOperationException("Pass the preview feed");
        VisualPackage Read(string path)=>VisualPackage.Read(path,File.ReadAllText(Path.Combine(path,"current.json")));
        var revised=Read(feed);var receipts=new List<object>();settings.Quality="Ultra";settings.Motion=false;
        settings.Lighting="OLED stage";settings.AutomaticPeak=false;settings.PeakNits=240;settings.PaperWhite=203;
        void Load(VisualPackage package){renderer!.Resize(1114,762,settings);renderer.ReloadScene(settings,camera);camera.Update(notes,0,1114,762);renderer.ReloadVisuals(package,notes,camera,settings,0,harmony.Snapshot);}
        void Capture(string label,string instrument,string view,int w=1114,int h=762){
            settings.Instrument=instrument;renderer!.Resize(w,h,settings);renderer.ReloadScene(settings,camera);camera.Preset(view);notes.Panic();
            foreach(int n in new[]{53,56,63,68})notes.Message(NoteEngine.Pack(0x90,n,100),0);
            for(int f=0;f<=30;f++){double t=f/60.0;notes.Step(t,1/60f);camera.Update(notes,1/60f,w,h);renderer.Render(notes,camera,settings,t,null,false);}
            using(var picture=renderer.Capture()){
                picture.Save(Path.Combine(root,label+".png"),ImageFormat.Png);
                if(label.StartsWith("after-")&&view=="Hero")foreach(var point in new[]{new Point(0,0),new Point(w-1,0),new Point(0,h-1),new Point(w-1,h-1)}){
                    var pixel=picture.GetPixel(point.X,point.Y);if(pixel.R!=0||pixel.G!=0||pixel.B!=0)throw new InvalidDataException($"Nonblack empty corner {label}/{point}: {pixel}");
                }
            }
            renderer.CheckError();receipts.Add(new{label,instrument,view,w,h,nonFinite=renderer.CheckFiniteHdr(),gpu=renderer.GpuTiming});
        }
        if(Program.Option("--baseline-feed") is string baseline){settings.AdaptivePaperWhite=false;settings.Lighting="Studio";Load(Read(baseline));Capture("before-hero","glass-piano","Hero");Capture("before-action","glass-piano","Action");}
        settings.AdaptivePaperWhite=true;settings.Lighting="OLED stage";Load(revised);
        var ramps=renderer!.ValidateColorOutput();
        Capture("after-hero","glass-piano","Hero");Capture("after-action","glass-piano","Action");
        Capture("after-portrait","glass-piano","Hero",720,1280);
        foreach(var instrument in InstrumentCatalog.All.Where(x=>x.Id!="glass-piano"))Capture(instrument.Id,instrument.Id,"Hero",853,479);
        File.WriteAllText(Path.Combine(root,"color-verification.json"),JsonSerializer.Serialize(new{revision=revised.Revision,ramps,receipts},new JsonSerializerOptions{WriteIndented=true}));
    }
}
