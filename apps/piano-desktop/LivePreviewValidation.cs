using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Arsenal.Piano.Core;
namespace Arsenal.Piano;

public sealed partial class MainWindow
{
    void ValidateLivePreview(string directory)
    {
        string feed=Program.Option("--live-preview")??throw new InvalidOperationException("Pass a built preview directory.");
        string json=File.ReadAllText(Path.Combine(feed,"current.json"));
        var manifest=JsonSerializer.Deserialize<VisualPackage.Manifest>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
        var baseline=VisualPackage.Read(feed,json);var results=new List<object>();int cases=0;
        VisualPackage Variant(string name,Dictionary<string,string> changes){
            var files=new Dictionary<string,string>();string target=Path.Combine(directory,"revisions",name);Directory.CreateDirectory(target);
            foreach(string file in manifest.Files.Keys){using var source=baseline.Resource(file);using var bytes=new MemoryStream();source.CopyTo(bytes);byte[] data=changes.TryGetValue(file,out var text)?System.Text.Encoding.UTF8.GetBytes(text):bytes.ToArray();File.WriteAllBytes(Path.Combine(target,file),data);}
            var catalog=JsonNode.Parse(File.ReadAllText(Path.Combine(target,"collection.catalog.json")))!;catalog["bundleSha256"]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(target,"instruments.js"))));File.WriteAllText(Path.Combine(target,"collection.catalog.json"),catalog.ToJsonString());
            foreach(string file in manifest.Files.Keys)files[file]=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(target,file))));
            return VisualPackage.Read(directory,JsonSerializer.Serialize(new VisualPackage.Manifest(1,name,files)));
        }
        settings.Instrument="glass-piano";settings.Quality="High";settings.Motion=false;renderer!.Resize(853,479,settings);renderer.ReloadScene(settings,camera);
        notes.Panic();harmony.Reset();recording.Clear();recordStart=Time;recordingOn=true;
        void Send(int s,int n,int v=0)=>Message(NoteEngine.Pack(s,n,v),Time);
        void Frame(){double time=Time;notes.Step(time,.016f);camera.Update(notes,.016f,853,479);renderer.Render(notes,camera,settings,time,harmony.Snapshot);renderer.CheckError();}
        Send(0x90,60,100);Send(0x90,64,100);Send(0x90,67,100);Send(0xB0,64,127);Send(0x80,64);Send(0x80,67);
        double deadline=Time+4;while(harmony.Snapshot.Chord.Name!="C"){if(Time>deadline)throw new TimeoutException("Harmony seed failed");Frame();Thread.Sleep(5);}
        Frame();camera.Orbit(2,1);camera.Update(notes,0,853,479);var originalView=camera.View;var originalProjection=camera.Projection;
        var originalEvents=recording.ToArray();int originalVoices=notes.SoundingCount;long originalStrikes=notes.Strikes;
        void Continuity(){if(notes.SoundingCount!=originalVoices||notes.Strikes!=originalStrikes||!notes.Pedal||!notes.Notes[39].Held||!recordingOn||!recording.SequenceEqual(originalEvents)||harmony.Snapshot.Chord.Name!="C"||camera.View!=originalView||camera.Projection!=originalProjection)throw new InvalidOperationException("Preview changed performance/camera state");}
        void Accept(VisualPackage package){var watch=Stopwatch.StartNew();renderer.ReloadVisuals(package,notes,camera,settings,Time,harmony.Snapshot);Continuity();results.Add(new{package.Revision,accepted=true,milliseconds=watch.Elapsed.TotalMilliseconds});cases++;}
        void Reject(VisualPackage package){string revision=renderer.VisualRevision;var watch=Stopwatch.StartNew();string error="";try{renderer.ReloadVisuals(package,notes,camera,settings,Time,harmony.Snapshot);}catch(Exception e){error=e.Message;}if(error.Length==0||renderer.VisualRevision!=revision)throw new InvalidOperationException("Invalid revision replaced the active visuals");Continuity();Frame();results.Add(new{package.Revision,accepted=false,milliseconds=watch.Elapsed.TotalMilliseconds,error});cases++;}
        Accept(baseline);Frame();using(var picture=renderer.Capture())picture.Save(Path.Combine(directory,"before.png"));
        string post=baseline.Text("post.frag");
        Reject(Variant("obsolete-resolve",new(){["post.frag"]=post.Replace("sceneMs","oldSceneMs")}));
        Accept(Variant("visible-update",new(){["post.frag"]=post.Replace("frag=vec4(c,1);","frag=vec4(c*vec3(.3,1.,.3),1);")}));Frame();
        using(var before=new Bitmap(Path.Combine(directory,"before.png")))using(var after=renderer.Capture()){
            after.Save(Path.Combine(directory,"after.png"));int tinted=0;
            // Sample illuminated geometry, not one background pixel: zero black
            // correctly remains zero under a multiplicative color treatment.
            for(int y=0;y<before.Height;y+=8)for(int x=0;x<before.Width;x+=8){var a=before.GetPixel(x,y);var b=after.GetPixel(x,y);if(a.R+a.B>60&&b.R+b.B<(a.R+a.B)*.6)tinted++;}
            if(tinted<25)throw new InvalidOperationException("Accepted shader did not tint illuminated geometry");
        }
        for(int i=0;i<3;i++)Reject(Variant("invalid-shader-"+i,new(){["post.frag"]="#version 330 core\nnot valid GLSL"}));
        Reject(Variant("nan-output",new(){["post.frag"]=post.Replace("frag=vec4(c,1);","frag=vec4(0.0/(exposure-exposure));")}));
        Reject(Variant("nan-hdr-only",new(){["post.frag"]=post.Replace("frag=vec4(c,1);","frag=hdrOutput==1?vec4(0.0/(exposure-exposure)):vec4(c,1);")}));
        Reject(Variant("nan-windows-sdr-only",new(){["post.frag"]=post.Replace("frag=vec4(c,1);","frag=windowsOutput==1&&hdrOutput==0?vec4(0.0/(exposure-exposure)):vec4(c,1);")}));
        Reject(Variant("script-error",new(){["instruments.js"]="throw Error('Expected reload initialization failure');"}));
        Reject(Variant("infinite-init",new(){["instruments.js"]="while(true){}"}));
        Reject(Variant("infinite-frame",new(){["instruments.js"]=baseline.Text("instruments.js")+";globalThis.nativeFrame=()=>{while(true){}};"}));
        var delayed=Variant("delayed-error",new(){["instruments.js"]=baseline.Text("instruments.js")+";{let frames=0;const old=nativeFrame;globalThis.nativeFrame=(...a)=>{if(++frames>2)throw Error('Expected delayed frame failure');return old(...a);};}"});
        Accept(delayed);Frame();bool rolledBack=false;try{Frame();}catch{rolledBack=renderer.RollbackVisuals();}if(!rolledBack||renderer.VisualRevision!="visible-update")throw new InvalidOperationException("Delayed failure did not restore previous revision");Continuity();Frame();cases++;
        settings.Instrument="upright";Frame();if(renderer.Instrument!="upright")throw new InvalidOperationException("Rollback lost the complete collection");cases++;
        // Simulate the driver callback while the render thread is blocked in a bad edit.
        // These must be processed once, in order, at their original arrival timestamps.
        var queued=new List<MidiPacket>();int eventOffset=recording.Count;int generation=midi.Generation;
        var blocked=Variant("queued-midi",new(){["instruments.js"]="while(true){}"});double began=Platform.WindowsMidi.Now;
        var producer=Task.Run(()=>{foreach(int data in new[]{NoteEngine.Pack(0x80,60,0),NoteEngine.Pack(0xB0,64,0),NoteEngine.Pack(0x90,62,100),NoteEngine.Pack(0x80,62,0)}){
            Thread.Sleep(40);var packet=new MidiPacket(data,Platform.WindowsMidi.Now,generation);queued.Add(packet);midi.Queue.Enqueue(packet);
        }});
        Reject(blocked);double ended=Platform.WindowsMidi.Now;producer.GetAwaiter().GetResult();demo=false;PumpPerformance(Time);
        if(recording.Count!=eventOffset+queued.Count||queued.Any(p=>p.Time<=began||p.Time>=ended))throw new InvalidOperationException("MIDI did not arrive during reload");
        for(int i=0;i<queued.Count;i++)if(recording[eventOffset+i].Data!=queued[i].Data||Math.Abs(recording[eventOffset+i].Time-(queued[i].Time-start-recordStart))>1e-6)throw new InvalidOperationException("Queued MIDI timing/order changed");
        deadline=Time+3;while(harmony.Snapshot.Sounding.Length>0){if(Time>deadline)throw new TimeoutException("Note release failed");Thread.Sleep(5);}
        if(notes.SoundingCount!=0)throw new InvalidOperationException("Reload left stuck notes");recordingOn=false;
        File.WriteAllText(Path.Combine(directory,"live-preview-check.json"),JsonSerializer.Serialize(new{cases,results,recordedEvents=recording.Count,queuedDuringReload=queued.Count,stuckVoices=notes.SoundingCount,performanceStatePreserved=true,cameraPreserved=true},new JsonSerializerOptions{WriteIndented=true}));
    }
}
