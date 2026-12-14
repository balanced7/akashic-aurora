using System.IO.Compression;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Arsenal.Piano.Core;
using Arsenal.Piano.Scripting;

string root=Path.GetFullPath(args.Single());
Stream Resource(string suffix)=>File.OpenRead(suffix.StartsWith("collection.")
    ? Path.Combine(root,"collection",suffix[11..]):Path.Combine(root,suffix));
var settings=new Settings();var notes=new NoteEngine();
var camera=new SceneCamera(Matrix4x4.CreateLookAt(new(106.4f,72.8f,78.7f),new(-7.3f,10.5f,-23.4f),Vector3.UnitY),
    Matrix4x4.CreatePerspectiveFieldOfView(.6f,16f/9,.5f,1200),ClipDepth.ZeroToOne,853,479);
int count=0;
void Check(bool ok,string message){if(!ok)throw new Exception(message);}
void Reject(Action action){try{action();}catch(InvalidDataException){return;}catch(InvalidOperationException){return;}throw new Exception("Expected rejection");}
using(var runtime=new V8SceneRuntime(Resource,watchdog:true)) foreach(var instrument in InstrumentCatalog.All){
    settings.Instrument=instrument.Id;runtime.Load(instrument.Id,settings);notes.Panic();
    var initial=runtime.State.Asset;var initialAttributes=initial.Meshes.SelectMany(m=>m.Attributes).Sum(a=>a.Data.Length);
    using var source=Resource($"collection.{instrument.Id}.json.gz");var baked=SceneState.ReadCompressed(source);
    Check(initial.Meshes.Count>0 && initial.Textures.Select(t=>t.Png).SequenceEqual(baked.Asset.Textures.Select(t=>t.Png)),"Missing baked geometry/canvas: "+instrument.Id);
    for(int frame=0;frame<20;frame++){
        double time=frame/60.0;
        if(frame==2)foreach(int midi in new[]{21,36,60,61,64,67,108})notes.Message(NoteEngine.Pack(0x90,midi,100),time);
        if(frame==8)notes.Message(NoteEngine.Pack(0xB0,64,127),time);
        if(frame==10)foreach(int midi in new[]{21,36,60,61,64,67,108})notes.Message(NoteEngine.Pack(0x80,midi,0),time);
        if(frame==14)notes.Message(NoteEngine.Pack(0xB0,64,0),time);
        notes.Step(time,1/60f);
        var delta=runtime.Update(notes,camera with{Width=frame<12?853:720,Height=frame<12?479:1280},settings,time,1/60f);
        Check(delta.Meshes.Count==initial.Meshes.Count && runtime.State.Revision==frame+1,"Dropped scene frame");
        Check(ReferenceEquals(runtime.State.Asset,initial),"Rebuilt static asset each frame");
        Check(delta.Meshes.SelectMany(m=>m.Attributes).Sum(a=>a.Data.Length)<initialAttributes,"Whole geometry replayed");
    }
    Check(notes.SoundingCount==0,"Stuck test voice");count++;Console.WriteLine($"PASS {instrument.Id}: baked textures, 20 live deltas, note/pedal release, resize");
}
// A malformed script output must not leave the runtime resumable after its
// version counters have advanced. A fresh load is the only recovery here.
byte[] fixture;
using(var stream=new MemoryStream()){
    using(var zip=new GZipStream(stream,CompressionMode.Compress,true))JsonSerializer.Serialize(zip,new SceneFrame{Meshes=[new(){Id=3,Matrix=SceneCamera.Values(Matrix4x4.Identity),Vertices=3,Count=1,DrawCount=3,Attributes=[new(){Name="position",Size=3,Data=new float[9]}]}]});
    fixture=stream.ToArray();
}
using var fixtureStream=new MemoryStream(fixture);
var textureFrame=SceneState.ReadCompressed(fixtureStream).Asset;
textureFrame.Textures.Add(new(){Id=8,Width=2,Height=2,Data=[1],Commands=JsonSerializer.SerializeToElement(Array.Empty<string>())});
var invalidFrames=new Dictionary<string,string>{
    ["topology"]="{\"meshes\":[]}",
    ["float overflow"]= """{"meshes":[{"id":3,"matrix":[1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1],"count":1,"drawCount":3,"attributes":[{"name":"position","size":3,"data":[0,0,0,0,0,0,0,0,1e100]}]}]}""",
    ["late texture payload"]=JsonSerializer.Serialize(textureFrame)
};
foreach(var (name,json) in invalidFrames){
string malformed="function nativeInit(){return '{}'} function nativeFrame(){return "+JsonSerializer.Serialize(json)+"}";
using var runtime=new V8SceneRuntime(s=>s=="instruments.js"?new MemoryStream(Encoding.UTF8.GetBytes(malformed)):new MemoryStream(fixture),true);
    runtime.Load("fixture",settings);var published=runtime.State.Frame;
    Reject(()=>runtime.Update(notes,camera,settings,0,0));
    Check(runtime.IsFaulted&&runtime.State.Revision==0&&ReferenceEquals(published,runtime.State.Frame),"Fault partially published");
    Reject(()=>runtime.Update(notes,camera,settings,0,0));
    runtime.Load("fixture",settings);Check(!runtime.IsFaulted,"Reload did not reset fault");
    Console.WriteLine($"PASS {name} faults until full reload; previous published state intact");count++;
}
Console.WriteLine($"{count}/{count} passed without a graphics context or MIDI device");
