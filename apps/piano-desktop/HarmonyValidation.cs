using System.Diagnostics;
using System.Text.Json;
using Arsenal.Piano.Core;
using Arsenal.Piano.Graphics;
using Arsenal.Piano.Platform;
namespace Arsenal.Piano;

internal static class HarmonyValidation
{
    static void Require(bool condition,string why){if(!condition)throw new InvalidDataException(why);}
    static void Until(Func<bool> condition,int milliseconds=4000){var watch=Stopwatch.StartNew();while(!condition()){if(watch.ElapsedMilliseconds>milliseconds)throw new TimeoutException("Harmony condition did not arrive.");Thread.Sleep(5);}}
    sealed class GateEvaluator(IHarmonyEvaluator inner,ManualResetEventSlim entered,ManualResetEventSlim release) : IHarmonyEvaluator
    {
        bool first=true;
        public void Reset(string configuration)=>inner.Reset(configuration);
        public void Configure(string configuration)=>inner.Configure(configuration);
        public HarmonySnapshot Advance(string events,double time){if(first){first=false;entered.Set();release.Wait(3000);}return inner.Advance(events,time);}
        public void Dispose()=>inner.Dispose();
    }
    public static int Run()
    {
        var rows=new List<object>();string script=SceneAsset.Text("harmony.js");var clock=Stopwatch.StartNew();double Time()=>clock.Elapsed.TotalSeconds;
        void Check(string name,Action body){var watch=Stopwatch.StartNew();body();rows.Add(new{name,passed=true,ms=watch.Elapsed.TotalMilliseconds});}
        try{
            Check("Actual V8 bundle: chord, retriggers, immutable result, panic",()=>{
                using var worker=new HarmonyWorker(new(),Time,script);
                foreach(int n in new[]{60,64,67})worker.Push(NoteEngine.Pack(0x90,n,100),Time());
                Until(()=>worker.Snapshot.Chord.Name=="C");var old=worker.Snapshot;
                worker.Push(NoteEngine.Pack(0x80,60,0),Time());worker.Push(NoteEngine.Pack(0x90,60,100),Time());
                Until(()=>worker.Snapshot.Trail.Length==4);Require(old.Trail.Length==3,"Published snapshots must be immutable.");
                worker.Reset();Require(worker.Snapshot.Chord.Name=="","Panic invalidates immediately.");Thread.Sleep(180);Require(worker.Snapshot.Sounding.Length==0,"No pre-panic note returns.");
            });
            Check("Staccato triad is briefly named without retaining sounding notes",()=>{
                using var worker=new HarmonyWorker(new(),Time,script);
                foreach(int n in new[]{60,64,67})worker.Push(NoteEngine.Pack(0x90,n,100),Time());
                foreach(int n in new[]{60,64,67})worker.Push(NoteEngine.Pack(0x80,n,0),Time());
                Until(()=>worker.Snapshot.Chord.Name=="C"&&worker.Snapshot.Chord.Status=="Recent");Require(worker.Snapshot.Sounding.Length==0,"Staccato display must not retain sounding state.");Until(()=>worker.Snapshot.Chord.Name=="");
            });
            Check("Overflow reseeds analysis only, including the final note-off",()=>{
                using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
                using var worker=new HarmonyWorker(new(),Time,c=>new GateEvaluator(new V8HarmonyEvaluator(c,script),entered,release));
                Require(entered.Wait(3000),"Worker entered evaluator.");
                for(int i=0;i<10000;i++)worker.Push(NoteEngine.Pack(i%2==0?0x90:0x80,60,100),Time());
                worker.Push(NoteEngine.Pack(0x90,67,90),Time());release.Set();
                Until(()=>worker.Snapshot.Sounding.SequenceEqual(new[]{67}));Require(worker.Timing.Recoveries>0,"Overflow recovery observed.");
            });
            Check("Configuration and panic invalidate an in-flight evaluation",()=>{
                using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
                using var worker=new HarmonyWorker(new(),Time,c=>new GateEvaluator(new V8HarmonyEvaluator(c,script),entered,release));
                Require(entered.Wait(3000),"Worker entered evaluator.");foreach(int n in new[]{60,64,67})worker.Push(NoteEngine.Pack(0x90,n,100),Time());
                worker.Configure(new(){ModeTonic=2,HarmonyKey="D minor"});worker.Reset();release.Set();
                Until(()=>worker.Snapshot.Status=="Ready");Require(worker.Snapshot.Sounding.Length==0&&worker.Snapshot.Chord.Name=="","Stale generation was rejected.");
            });
            Check("Nashville settings reach the worker and update a held inversion",()=>{
                var settings=new Settings{NashvilleNumbers=true,NashvilleKey="C major"};
                using var worker=new HarmonyWorker(settings,Time,script);
                foreach(int n in new[]{59,62,65,67})worker.Push(NoteEngine.Pack(0x90,n,100),Time());
                Until(()=>worker.Snapshot.Numbers.Text=="5^7/7");Require(worker.Snapshot.Numbers.Display=="5⁷/7","Display keeps extension separate from degree.");
                settings.NashvilleKey="G major";worker.Configure(settings);Until(()=>worker.Snapshot.Numbers.Text=="1^7/3");
                settings.NashvilleNumbers=false;worker.Configure(settings);Until(()=>worker.Snapshot.Status=="Ready"&&!worker.Snapshot.Numbers.Enabled);
                Require(worker.Snapshot.Numbers.Display=="","Disabled numbers disappear without releasing notes.");
            });
            Check("Idle maintenance expires phrase without further MIDI",()=>{
                double manual=0;using var worker=new HarmonyWorker(new(),()=>Volatile.Read(ref manual),script);
                worker.Push(NoteEngine.Pack(0x90,60,100),0);worker.Push(NoteEngine.Pack(0x80,60,0),.02);Volatile.Write(ref manual,.1);
                Until(()=>worker.Snapshot.Trail.Length==1);Volatile.Write(ref manual,9);Until(()=>worker.Snapshot.Trail.Length==0);
            });
            Check("Tonic lock resolves the existing phrase without erasing it",()=>{
                double manual=0;using var worker=new HarmonyWorker(new(),()=>Volatile.Read(ref manual),script);
                var ns=new[]{60,62,64,65,67,69,71};for(int i=0;i<ns.Length;i++){worker.Push(NoteEngine.Pack(0x90,ns[i],100),i*.25);worker.Push(NoteEngine.Pack(0x80,ns[i],0),i*.25+.15);}Volatile.Write(ref manual,2);
                Until(()=>worker.Snapshot.Trail.Length==7);worker.Configure(new(){ModeTonic=0});Volatile.Write(ref manual,2.1);
                Until(()=>worker.Snapshot.Mode.Status=="Likely");Require(worker.Snapshot.Mode.Id=="ionian"&&worker.Snapshot.Trail.Length==7,"Tonic lock keeps phrase evidence.");
            });
            Check("Throwing script reports analysis failure",()=>{
                using var worker=new HarmonyWorker(new(),Time,"function harmonyReset(){}; function harmonyConfigure(){}; function harmonyAdvance(){throw Error('drill');}");
                Until(()=>worker.Snapshot.Status.StartsWith("Analysis unavailable"));Require(!worker.Timing.Running,"Worker exited after failure.");
            });
            Check("Stalled V8 evaluation has a deadline and bounded shutdown",()=>{
                var worker=new HarmonyWorker(new(),Time,"function harmonyReset(){}; function harmonyConfigure(){}; function harmonyAdvance(){while(true){}}");
                Until(()=>worker.Snapshot.Status.StartsWith("Analysis unavailable"),3000);var watch=Stopwatch.StartNew();worker.Dispose();Require(watch.ElapsedMilliseconds<800,"Bounded shutdown.");
            });
            Check("Close during script evaluation cancels without stale publication",()=>{
                var worker=new HarmonyWorker(new(),Time,"function harmonyReset(){}; function harmonyConfigure(){}; function harmonyAdvance(){while(true){}}");
                Thread.Sleep(100);var watch=Stopwatch.StartNew();worker.Dispose();Require(watch.ElapsedMilliseconds<800,"Close bound.");Require(worker.Snapshot.Chord.Name=="","Disposed worker cannot publish.");
            });
            File.WriteAllText(Path.Combine(Program.DataRoot,"harmony-validation.json"),JsonSerializer.Serialize(new{passed=rows.Count,rows},new JsonSerializerOptions{WriteIndented=true}));return 0;
        }catch(Exception e){File.WriteAllText(Path.Combine(Program.DataRoot,"harmony-validation.json"),JsonSerializer.Serialize(new{passed=rows.Count,rows,error=e.ToString()},new JsonSerializerOptions{WriteIndented=true}));return 1;}
    }
}
