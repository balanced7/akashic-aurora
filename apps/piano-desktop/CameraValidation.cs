using System.Drawing.Imaging;
using System.Text.Json;
using Arsenal.Piano.Core;
using OpenTK.Mathematics;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    // Every simulated frame is checked; selected frames go through the real renderer.
    void ValidateCameras(string root)
    {
        var rows=new List<object>();int checkedFrames=0;settings.Quality="Ultra";settings.Motion=false;
        foreach(string instrument in new[]{"glass-piano","concert-grand"})
        foreach(var (width,height) in new[]{(1114,762),(720,1280),(3840,2160)}){
            settings.Instrument=instrument;notes.Panic();camera.Preset("Dynamic");renderer!.Resize(width,height,settings);renderer.ReloadScene(settings,camera);
            bool movie=Program.Arguments.Contains("--camera-motion")&&instrument=="glass-piano"&&width==1114;
            string motion=Path.Combine(root,"camera-motion");if(movie)Directory.CreateDirectory(motion);
            double time=0;int[] keys=[60,64,67,72];
            void Send(int status,int pitch,int velocity)=>notes.Message(NoteEngine.Pack(status,pitch,velocity),time);
            void Phrase(int[] pitches){notes.Panic();keys=pitches;foreach(int m in keys)Send(0x90,m,105);}
            void Capture(string label){
                SyncCameraUi();if((string?)view.SelectedItem!=settings.View||followCamera.Checked!=settings.Follow)throw new InvalidOperationException("Camera controls disagree with active mode");
                renderer.CheckError();using var image=renderer.Capture();string name=$"camera-{instrument}-{width}x{height}-{label}.png";image.Save(Path.Combine(root,name),ImageFormat.Png);
                rows.Add(new{instrument,width,height,label,mode=settings.View,shot=camera.ShotName,settings.Follow,span=camera.FramedSpan,distance=(camera.Eye-camera.Target).Length,eye=new[]{camera.Eye.X,camera.Eye.Y,camera.Eye.Z},target=new[]{camera.Target.X,camera.Target.Y,camera.Target.Z},image=name});
            }
            Phrase(keys);
            for(int frame=0;frame<44*60;frame++){
                time=frame/60.0;
                if(frame==4*60){Send(0xB0,64,127);foreach(int m in keys)Send(0x80,m,0);}
                if(frame==8*60)Phrase([36,60,72,84]);
                if(frame==16*60)Phrase([84,88,91]);
                if(frame==32*60)Phrase([36,40,43]);
                if(frame==36*60)Phrase([60,64,67]);
                if(frame==40*60)notes.Panic();
                notes.Step(time,1/60f);camera.Update(notes,1/60f,width,height);
                for(int i=0;i<88;i++){
                    var note=notes.Notes[i];double age=time-note.Strike;
                    if(!note.Held&&!note.Sounding&&!(note.StrikeId>0&&age>=0&&age<2.5))continue;
                    for(int corner=0;corner<8;corner++){
                        var point=new Vector4(NoteEngine.KeyX(i+21)+((corner&1)==0?-.6f:.6f),(corner&2)==0?0:1.7f,(corner&4)==0?-4:4,1);
                        var p=Vector4.TransformRow(point,camera.View*camera.Projection);
                        if(!float.IsFinite(p.W)||p.W<=0||Math.Abs(p.X/p.W)>.95f||Math.Abs(p.Y/p.W)>.95f||p.Z/p.W is <=-1 or >=1)
                            throw new InvalidOperationException($"{instrument} {width}x{height}, frame {frame}, pitch {i+21} escaped: {p}");
                    }
                }
                checkedFrames++;
                bool capture=frame is 360 or 720 or 1260 or 1860 or 2340;
                if(frame%(movie?3:12)==0||capture)renderer.Render(notes,camera,settings,time,null,false);
                if(movie&&frame%3==0){using var image=renderer.Capture();image.Save(Path.Combine(motion,$"{frame/3:0000}.png"),ImageFormat.Png);}
                if(capture)Capture($"{frame/60:00}s");
            }
            var before=camera.Eye;camera.Orbit(0,0);camera.Update(notes,0,width,height);
            if((before-camera.Eye).Length>.001f)throw new InvalidOperationException("Manual takeover jumped");
            renderer.Render(notes,camera,settings,time,null,false);Capture("custom");
        }
        File.WriteAllText(Path.Combine(root,"camera-verification.json"),JsonSerializer.Serialize(new{rows,checkedFrames,controlsSynchronized=true,manualPosePreserved=true,keyboardBoundsPassed=true},new JsonSerializerOptions{WriteIndented=true}));
    }
}
