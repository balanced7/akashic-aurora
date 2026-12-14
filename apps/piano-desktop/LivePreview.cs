using System.Diagnostics;
using System.Text.Json;
using Arsenal.Piano.Platform;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    readonly string? previewRoot=Program.Option("--live-preview");
    readonly Label previewLabel=new(){AutoSize=true,MaximumSize=new Size(ContentWidth,0),ForeColor=Muted,Margin=new Padding(0,4,0,12)};
    PreviewFeed? previewFeed;
    bool previewPaused,previewReloadRequested;
    string previewOutcome="Waiting for the first visual update",previewBuilder="";
    void StartPreview(){if(previewRoot!=null){previewFeed=new(previewRoot);ShowPage("Scene");}}
    void PollPreview(double now)
    {
        if(previewFeed==null||renderer==null)return;
        if(previewBuilder!=previewFeed.Message){previewBuilder=previewFeed.Message;UpdatePreviewLabel();}
        if(previewPaused&&!previewReloadRequested)return;
        var update=previewFeed.Take();if(update==null)return;
        previewReloadRequested=false;
        if(update.Package==null){PreviewResult("Update rejected: "+update.Error,false);return;}
        var timer=Stopwatch.StartNew();
        try{
            renderer.ReloadVisuals(update.Package,notes,camera,settings,now,harmony.Snapshot);
            renderer.RefreshCameraPresets(camera);
            PreviewResult("Updated "+DateTime.Now.ToString("HH:mm:ss")+" · "+timer.ElapsedMilliseconds+" ms reload",true);
        }catch(Exception e){PreviewResult("Update rejected; previous visuals retained. "+e.Message,false);}
        // WinMM keeps queueing during GPU compilation; preserve packet timestamps.
        PumpPerformance(Time);
    }
    void UpdatePreviewLabel(){previewLabel.Text=(previewPaused?"Updates paused\n":"")+previewOutcome+"\n"+previewBuilder;}
    void PreviewResult(string outcome,bool accepted)
    {
        previewOutcome=outcome;UpdatePreviewLabel();Notify(outcome,accepted?5:12);
        var receipt=new{processId=Environment.ProcessId,revision=renderer?.VisualRevision,accepted,message=outcome,time=DateTimeOffset.UtcNow,notes=notes.SoundingCount,pedal=notes.Pedal,recording=recordingOn,settings,presentation=renderer?.PresentationDiagnostics};
        try{string dest=Path.Combine(Program.DataRoot,"live-preview-status.json"),temp=dest+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,dest,true);}catch(IOException){}
    }
    void ReloadPreview(){previewReloadRequested=true;previewFeed?.Retry();UpdatePreviewLabel();}
}
