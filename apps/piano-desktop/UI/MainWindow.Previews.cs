using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
using Arsenal.Piano.UI;
namespace Arsenal.Piano;
public sealed partial class MainWindow
{
    PreviewWorker? galleryWorker;
    readonly System.Windows.Forms.Timer galleryTimer=new(){Interval=33};
    readonly Dictionary<string,(Control Control,Func<Settings> Options,string Kind)> previewCards=[];
    ShaderStudio? shaderStudio;
    void RegisterPreview(string id,Control control,Func<Settings> options,string kind)=>previewCards[id]=(control,options,kind);
    void StartGallery(){if(Program.Arguments.Any(a=>a is "--render-catalog" or "--render-matrix"))return;galleryTimer.Tick+=(_,_)=>TickGallery();galleryTimer.Start();}
    void TickGallery(){
        if(closing)return;
        var visible=new List<PreviewWorker.Request>();
        foreach(var (id,item) in previewCards){
            if(item.Control is StudioButton card)card.AdvanceHover();
            var c=item.Control;
            if(WindowState==FormWindowState.Minimized||!Visible||!sidebar.Visible||!c.Visible||c.Parent==null||!c.Parent.ClientRectangle.IntersectsWith(c.Bounds))continue;
            var size=c is StudioButton?new Size(c.Width,Math.Max(1,c.Height-64)):c.ClientSize;
            double scale=Math.Min(1,560.0/Math.Max(size.Width,1));
            visible.Add(new(id,item.Options(),Math.Max(64,(int)(size.Width*scale)),Math.Max(36,(int)(size.Height*scale)),c is StudioButton b&&b.Hovered,item.Kind));
        }
        if(galleryWorker==null&&visible.Count>0)galleryWorker=new();
        var active=visible.OrderByDescending(v=>v.Hover).Take(3).ToArray();
        foreach(var (id,item) in previewCards)if(item.Control is StudioButton card&&card.PreviewStatus=="LIVE"&&!active.Any(r=>r.Id==id)){card.PreviewStatus="";card.Invalidate();}
        galleryWorker?.Submit(active);
        foreach(var f in galleryWorker?.Drain()??[]){
            if(!previewCards.TryGetValue(f.Id,out var item)||item.Control.IsDisposed){f.Image?.Dispose();continue;}
            if(item.Control is StudioButton card){
                if(f.Image!=null){var old=card.Preview;card.Preview=f.Image;old?.Dispose();}card.PreviewStatus=f.Image!=null?"LIVE":f.Status;card.Invalidate();
            }else if(item.Control is PictureBox box&&f.Image!=null){var old=box.Image;box.Image=f.Image;old?.Dispose();box.Invalidate();}
        }
    }
    Settings InstrumentPreview(string id)=>settings with{Instrument=id,KeyLook="original",ScaleHighlight=false,UnderKey="both",RuneSet="runes"};
    Settings KeyPreviewSettings(string id)=>settings with{Instrument="glass-piano",KeyLook=id,ScaleHighlight=false,UnderKey="off"};
    void OpenShaderStudio(){if(shaderStudio is{IsDisposed:false}){shaderStudio.Activate();return;}shaderStudio=new();shaderStudio.Show(this);}
}
