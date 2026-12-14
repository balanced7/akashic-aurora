using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
using OpenTK.Graphics.OpenGL4;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    void ValidateSpaceCatalog()
    {
        canvas.MakeCurrent();saveAllowed=false;
        string root=Program.Option("--catalog-dir")??Path.Combine(Program.DataRoot,"catalog");Directory.CreateDirectory(root);
        bool draft=Program.Arguments.Contains("--space-draft");var rows=new List<object>();double time=0;
        settings.Quality="High";settings.Lighting="OLED stage";settings.Exposure=1.15f;settings.Glow=.16f;
        settings.Reflection=1;settings.NoteLight=1;settings.ColorRichness=1;settings.DisplayMode="SDR";
        settings.Motion=true;settings.KeyLook="original";settings.UnderKey="off";settings.ScaleHighlight=false;settings.Lid=true;
        settings.Soundboard="wood";settings.BodyFlow="off";settings.SpaceBrightness=1;settings.SpaceDepth=1;
        settings.SpaceStars=1;settings.SpaceClouds=1;settings.SpaceSpeed=1;settings.BodyGlow=1;
        settings.Follow=false;settings.Instrument="glass-piano";notes.Panic();renderer!.ReloadScene(settings,camera);
        renderer.Resize(draft?1600:3840,draft?900:2160,settings);
        void View(float yaw,float elevation,float distance,float z=-25){camera.Preset("Custom");settings.TargetX=-3;settings.TargetY=-1;settings.TargetZ=z;settings.Distance=distance;settings.Yaw=yaw;settings.Elevation=elevation;settings.FieldOfView=32;camera.Configure(new());}
        void Frame(){time+=1.0/60;notes.Step(time,1/60f);camera.Update(notes,1/60f,renderer.Width,renderer.Height);renderer.Render(notes,camera,settings,time,null,false);}
        void Capture(string name){renderer.CheckError();int nonFinite=renderer.CheckFiniteHdr();if(nonFinite!=0)throw new InvalidDataException(name+": nonfinite HDR");using var picture=renderer.Capture();picture.Save(Path.Combine(root,name+".png"),ImageFormat.Png);rows.Add(new{name,width=renderer.Width,height=renderer.Height,nonFinite,renderer.ProgramCount,renderer.MeshCount,renderer.SourceHash,settings.Soundboard,settings.BodyFlow});File.WriteAllText(Path.Combine(root,"progress.json"),JsonSerializer.Serialize(rows));}
        View(.45f,.48f,185);for(int i=0;i<30;i++)Frame();Capture("wood-baseline");
        foreach(string bed in new[]{"midnight","nebula","galaxy","observatory"}){settings.Soundboard=bed;for(int i=0;i<30;i++)Frame();Capture("bed-"+bed);}
        settings.Soundboard="midnight";
        foreach(string flow in new[]{"tide","rune","veins","lattice"}){settings.BodyFlow=flow;for(int i=0;i<60;i++)Frame();Capture("body-"+flow);}
        settings.BodyFlow="off";settings.Soundboard="wood";Frame();Capture("wood-restored");
        settings.BodyFlow="veins";settings.BodyGlow=0;Frame();Capture("body-zero");
        ApplySpaceLook(true);View(.32f,.80f,145);for(int i=0;i<45;i++)Frame();Capture("observatory-overhead");
        View(.55f,.36f,155);for(int i=0;i<30;i++)Frame();Capture("observatory-full");
        View(.33f,.67f,90,-31);for(int i=0;i<30;i++)Frame();Capture("observatory-close");
        settings.Motion=false;Frame();Capture("paused-a");Frame();Capture("paused-b");
        settings.SpaceStars=0;Frame();Capture("clouds-only");settings.SpaceStars=1.15f;settings.SpaceClouds=0;Frame();Capture("stars-only");
        settings.SpaceClouds=1;settings.SpaceDepth=0;Frame();Capture("depth-zero");settings.SpaceDepth=1.15f;
        View(1.15f,.15f,100,-28);Frame();Capture("grazing");
        settings.SpaceBrightness=0;Frame();Capture("zero-light");settings.SpaceBrightness=2;settings.SpaceStars=2;settings.SpaceClouds=2;Frame();Capture("maximum-light");
        ApplySpaceLook(true);settings.Motion=true;settings.KeyLook="copper-prism";settings.KeyMist=.6f;View(.55f,.42f,170);
        foreach(int n in new[]{36,48,55,60,64,67,72,79})notes.Message(NoteEngine.Pack(0x90,n,103),time);
        for(int i=0;i<25;i++)Frame();Capture("observatory-performance");
        settings.Lid=false;for(int i=0;i<90;i++)Frame();Capture("lid-closed");settings.Lid=true;for(int i=0;i<90;i++)Frame();
        GL.Finish();renderer.ResetGpuTiming();var delivery=new List<double>();var watch=Stopwatch.StartNew();
        while(watch.Elapsed.TotalSeconds<10){double start=watch.Elapsed.TotalMilliseconds;Frame();GL.Finish();delivery.Add(watch.Elapsed.TotalMilliseconds-start);}
        Frame();delivery.Sort();rows.Add(new{benchmark="observatory with copper keys and body",renderer.Gpu,renderer.GpuTiming,settings.Quality,
            cpuGpuFrameMs=new{samples=delivery.Count,mean=delivery.Average(),p95=delivery[(int)((delivery.Count-1)*.95)],worst=delivery[^1],overBudgetPercent=100.0*delivery.Count(x=>x>16.667)/delivery.Count},scope="Offscreen CPU plus GPU completed frame; excludes presentation",durationSeconds=watch.Elapsed.TotalSeconds});
        if(Program.Arguments.Contains("--space-motion")){
            notes.Panic();settings.KeyLook="original";View(.45f,.48f,185);string motion=Path.Combine(root,"motion");Directory.CreateDirectory(motion);
            for(int i=0;i<90;i++){settings.Yaw=.45f+i*.0015f;Frame();Frame();using var image=renderer.Capture();image.Save(Path.Combine(motion,$"{i:0000}.png"),ImageFormat.Png);}
        }
        if(Program.Arguments.Contains("--space-preview-check")){
            try{rows.Add(ValidateSpacePreview(root));}finally{canvas.MakeCurrent();}
        }
        var runtimeSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Graphics.SceneAsset.Text("instruments.js")))).ToLowerInvariant();
        File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{hardwareMidiEnabled=Program.HardwareMidiEnabled,runtimeSha256,rows},new JsonSerializerOptions{WriteIndented=true}));Close();
    }
    static object ValidateSpacePreview(string root)
    {
        using var worker=new Graphics.PreviewWorker();
        var request=new Graphics.PreviewWorker.Request("space-lid",new Settings{Instrument="glass-piano",Soundboard="observatory",BodyFlow="veins",Lid=true,Motion=false,ScaleHighlight=false,NoteLight=0},564,300,Paused:true);
        string Stable(bool open,string name){
            worker.Submit([request with{Settings=request.Settings with{Lid=open}}]);
            var watch=Stopwatch.StartNew();string prior="";int same=0;
            while(watch.Elapsed.TotalSeconds<15){
                Application.DoEvents();Thread.Sleep(20);
                if(worker.Failure.Length>0)throw new InvalidOperationException(worker.Failure);
                foreach(var frame in worker.Drain()){
                    using var picture=frame.Image??throw new InvalidOperationException(frame.Status);
                    using var memory=new MemoryStream();picture.Save(memory,ImageFormat.Png);
                    string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memory.ToArray()));
                    same=hash==prior?same+1:0;prior=hash;
                    if(watch.Elapsed.TotalSeconds>1&&same>=3){picture.Save(Path.Combine(root,name+".png"),ImageFormat.Png);return hash;}
                }
            }
            throw new TimeoutException("Preview did not settle: "+name);
        }
        string open=Stable(true,"preview-open"),closed=Stable(false,"preview-closed"),reopened=Stable(true,"preview-reopened");
        if(open==closed||open!=reopened||worker.ResidentCount!=1)throw new InvalidDataException("Live lid preview did not switch and restore in one resident scene");
        return new{preview="Live lid open, closed, reopened",changed=open!=closed,restored=open==reopened,residentScenes=worker.ResidentCount};
    }
}
