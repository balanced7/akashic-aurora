using System.Text.Json;
namespace Arsenal.Piano;
public sealed partial class MainWindow
{
    int galleryPhase=-1;readonly List<double> gallerySamples=[];readonly List<object> galleryMeasurements=[];
    void BenchmarkGallery(double now,double ms){
        int phase=Math.Min(3,(int)(now/10));
        if(phase!=galleryPhase){
            if(galleryPhase>=0&&gallerySamples.Count>0){var sorted=gallerySamples.Order().ToArray();galleryMeasurements.Add(new{phase=galleryPhase,frames=sorted.Length,meanMs=sorted.Average(),p95Ms=sorted[(int)((sorted.Length-1)*.95)],previewScenes=galleryWorker?.ResidentCount??0,previewFrames=galleryWorker?.RenderedFrames??0});}
            gallerySamples.Clear();galleryPhase=phase;ShowPage(phase==0?"Scene":"Instruments");if(phase==2)instrumentCards["glass-piano"].Focus();else canvas.Focus();
        }
        if(phase<3&&now%10>4)gallerySamples.Add(ms);
        if(phase<3)return;
        string root=Path.Combine(Program.DataRoot,"gallery-validation");Directory.CreateDirectory(root);CaptureMenu(Path.Combine(root,"animated-gallery.png"));
        File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{hardwareMidiEnabled=Program.HardwareMidiEnabled,renderer!.Width,renderer.Height,quality=settings.Quality,rows=galleryMeasurements},new JsonSerializerOptions{WriteIndented=true}));BeginInvoke(Close);
    }
}
