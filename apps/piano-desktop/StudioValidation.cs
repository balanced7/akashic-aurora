using System.Text.Json;
using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
using Microsoft.ClearScript.V8;
namespace Arsenal.Piano;
internal static class StudioValidation
{
    internal static int Run()
    {
        string root=Path.Combine(Program.DataRoot,"studio-validation");Directory.CreateDirectory(root);
        using var worker=new PreviewWorker();var rows=new List<object>();
        void Check(PreviewWorker.Request request){
            worker.Submit([request]);int count=0;double first=-1;var costs=new List<double>();string? hash=null;bool changed=false;string status="";var watch=System.Diagnostics.Stopwatch.StartNew();
            while(watch.Elapsed.TotalSeconds<40){
                Application.DoEvents();Thread.Sleep(20);
                if(worker.Failure.Length>0)throw new InvalidOperationException(worker.Failure);
                foreach(var frame in worker.Drain()){
                    using var picture=frame.Image;
                    if(picture==null)throw new InvalidOperationException(request.Id+": "+frame.Status);
                    status=frame.Status;if(status.StartsWith("Compile error")||status.StartsWith("Held"))throw new InvalidOperationException(request.Id+": "+status);
                    using var memory=new MemoryStream();picture.Save(memory,System.Drawing.Imaging.ImageFormat.Png);string next=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memory.ToArray()));
                    hash??=next;changed|=next!=hash;costs.Add(frame.Milliseconds);if(first<0){first=watch.Elapsed.TotalSeconds;picture.Save(Path.Combine(root,request.Id+"-a.png"));}
                    count++;if(watch.Elapsed.TotalSeconds-first>1.2&&count>=4){picture.Save(Path.Combine(root,request.Id+"-b.png"));rows.Add(new{id=request.Id,frames=count,changed,meanMs=costs.Skip(1).DefaultIfEmpty(0).Average(),firstMs=costs[0],status});File.WriteAllText(Path.Combine(root,"progress.json"),JsonSerializer.Serialize(rows));return;}
                }
            }
            throw new TimeoutException("No live frames for "+request.Id);
        }
        try{
            Check(new("instrument-glass-piano",new Settings{ScaleHighlight=false},320,180,true));
            if(!Program.Arguments.Contains("--studio-quick")){
                foreach(var i in InstrumentCatalog.All.Where(i=>i.Id!="glass-piano"))Check(new("instrument-"+i.Id,new Settings{Instrument=i.Id,ScaleHighlight=false},320,180,true));
                foreach(var k in KeyboardLooks.All)Check(new("key-"+k.Id,new Settings{KeyLook=k.Id,ScaleHighlight=false},320,180,true,"key"));
            }
            using var engine=new V8ScriptEngine();engine.Execute(SceneAsset.Text("vfx-studio.js"));using var catalog=JsonDocument.Parse((string)engine.Invoke("vfxCatalog"));
            foreach(var chunk in catalog.RootElement.GetProperty("chunks").EnumerateArray().Where(c=>c.GetProperty("kind").GetString()!="helper")){
                string name=chunk.GetProperty("name").GetString()!;string source=(string)engine.Invoke("vfxCompile",JsonSerializer.Serialize(new{thumb=name}));Check(new("vfx-"+name,new Settings(),320,180,true,"shader",source));
                if(Program.Arguments.Contains("--studio-quick"))break;
            }
            foreach(var graph in catalog.RootElement.GetProperty("graphs").EnumerateObject()){string source=(string)engine.Invoke("vfxCompile",JsonSerializer.Serialize(new{graph=graph.Value}));Check(new("graph-"+graph.Name,new Settings(),320,180,true,"shader",source));}
            var drills=new List<string>();
            PreviewWorker.Frame Next(PreviewWorker.Request request){
                worker.Submit([request]);var watch=System.Diagnostics.Stopwatch.StartNew();
                while(watch.Elapsed.TotalSeconds<15){Application.DoEvents();Thread.Sleep(20);var pending=worker.Drain();if(pending.Length>0){foreach(var extra in pending.Skip(1))extra.Image?.Dispose();return pending[0];}if(worker.Failure.Length>0)throw new InvalidOperationException(worker.Failure);}
                throw new TimeoutException("No frame for recovery drill");
            }
            const string good="#version 330 core\n// Unicode runes Ω\nout vec4 fragColor;void main(){fragColor=vec4(.1,.7,.25,1);}";
            var request=new PreviewWorker.Request("rollback",new Settings(),160,90,true,"shader",good,Paused:true);
            using var baseline=Next(request).Image??throw new InvalidOperationException("Missing baseline");
            int expected=baseline.GetPixel(80,45).ToArgb();
            foreach(string bad in new[]{"#version 330 core\nthis is not GLSL", "#version 330 core\nuniform vec2 u_time;out vec4 fragColor;void main(){fragColor=vec4(u_time,0,1);}", "#version 330 core\nuniform float u_time[2];out vec4 fragColor;void main(){fragColor=vec4(u_time[0]+u_time[1]);}","#version 330 core\nuniform sampler2D source;out vec4 fragColor;void main(){fragColor=texture(source,vec2(.5));}"}){
                var frame=Next(request with{Source=bad});using var picture=frame.Image;
                if(!frame.Status.StartsWith("Compile error")||picture==null||picture.GetPixel(80,45).ToArgb()!=expected)throw new InvalidOperationException("Invalid shader replaced the running picture: "+frame.Status);
            }
            drills.Add("syntax, uniform type, uniform array and texture input errors retain previous pixels");
            var recovered=Next(request with{Source=good.Replace(".1,.7,.25",".8,.1,.3"),Width=192,Height=108});using(var picture=recovered.Image){if(picture==null||!recovered.Status.StartsWith("LIVE")||picture.Width!=192||picture.Height!=108||picture.GetPixel(80,45).ToArgb()==expected)throw new InvalidOperationException("Recovery or resize returned stale pixels");}
            drills.Add("valid revision recovers after errors and rejects stale dimensions");
            worker.Submit(Enumerable.Range(0,8).Select(i=>request with{Id="bounded-"+i}));Thread.Sleep(700);
            var queued=worker.Drain();try{if(worker.ResidentCount!=3||queued.Length!=3||queued.Any(f=>f.Image==null))throw new InvalidOperationException("Unbounded or incomplete preview working set");}finally{foreach(var f in queued)f.Image?.Dispose();}
            drills.Add("eight requests retain three scenes and three latest frames");
            worker.Submit([]);Thread.Sleep(250);foreach(var frame in worker.Drain())frame.Image?.Dispose();long inactive=worker.RenderedFrames;Thread.Sleep(300);if(worker.RenderedFrames!=inactive||worker.ResidentCount!=0)throw new InvalidOperationException("Hidden previews kept running");
            File.WriteAllText(Path.Combine(root,"verification.json"),JsonSerializer.Serialize(new{hardwareMidiEnabled=Program.HardwareMidiEnabled,hiddenStopped=true,drills,rows},new JsonSerializerOptions{WriteIndented=true}));return 0;
        }catch(Exception ex){File.WriteAllText(Path.Combine(root,"failure.txt"),ex.ToString());return 1;}
    }
}
