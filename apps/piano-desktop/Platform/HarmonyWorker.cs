using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Arsenal.Piano.Core;
using Microsoft.ClearScript.V8;
namespace Arsenal.Piano.Platform;

internal interface IHarmonyEvaluator : IDisposable
{
    void Reset(string configuration);
    void Configure(string configuration);
    HarmonySnapshot Advance(string events,double time);
}
internal sealed class V8HarmonyEvaluator : IHarmonyEvaluator
{
    readonly V8ScriptEngine engine=new();
    readonly Func<bool> cancelled;
    readonly object watchdogGate=new();
    readonly System.Threading.Timer watchdog;
    bool stopped;
    long deadline;
    static readonly JsonSerializerOptions JsonOptions=new(){PropertyNameCaseInsensitive=true};
    internal V8HarmonyEvaluator(Func<bool> cancelled,string script)
    {
        this.cancelled=cancelled;
        // ClearScript's continuation timer wraps Execute/Evaluate, not Invoke. Interrupt is
        // explicitly thread-safe; all other engine operations remain on the owning worker.
        watchdog=new(_=>{lock(watchdogGate){if(!stopped&&deadline!=0&&(cancelled()||Stopwatch.GetTimestamp()>=deadline))engine.Interrupt();}},null,25,25);
        Deadline(3000);
        try{engine.Execute(script);}catch{Dispose();throw;}finally{Disarm();}
    }
    void Deadline(int milliseconds=500){lock(watchdogGate)deadline=Stopwatch.GetTimestamp()+(long)(Stopwatch.Frequency*milliseconds/1000d);}
    void Disarm(){lock(watchdogGate)deadline=0;}
    public void Reset(string configuration){Deadline();try{engine.Invoke("harmonyReset");engine.Invoke("harmonyConfigure",configuration);}finally{Disarm();}}
    public void Configure(string configuration){Deadline();try{engine.Invoke("harmonyConfigure",configuration);}finally{Disarm();}}
    public HarmonySnapshot Advance(string events,double time)
    {
        Deadline();string json;try{json=(string)engine.Invoke("harmonyAdvance",events,time);}finally{Disarm();}
        if(json.Length>32768)throw new InvalidDataException("Harmony response exceeds its limit.");
        return JsonSerializer.Deserialize<HarmonySnapshot>(json,JsonOptions)??throw new InvalidDataException("Empty harmony response.");
    }
    public void Dispose(){lock(watchdogGate){if(stopped)return;stopped=true;}watchdog.Dispose();engine.Dispose();}
}
public sealed record HarmonyTiming(long Evaluations,double MeanMs,double P95Ms,double WorstMs,int Recoveries,bool Running);

/// <summary>A single UI producer feeds one isolated analysis thread. A frame only reads an immutable result.</summary>
public sealed class HarmonyWorker : IDisposable
{
    internal const int Capacity=2048;
    sealed class MidiStream(int[] seed)
    {
        public readonly int[] Seed=seed;
        public readonly ConcurrentQueue<(int Data,double Time)> Events=new();
        public int Count;
    }
    sealed record Inbox(string Configuration,MidiStream Stream);
    sealed record Publication(Inbox Owner,HarmonySnapshot Value);
    readonly MidiChase producerState=new();
    readonly Func<double> clock;
    readonly Thread thread;
    readonly Func<Func<bool>,IHarmonyEvaluator> factory;
    Inbox inbox;
    Publication? published;
    HarmonySnapshot? failure;
    HarmonyTiming timing=new(0,0,0,0,0,true);
    volatile bool disposed;
    int recoveries;
    static readonly HarmonySnapshot Waiting=new(){Status="Listening"};
    public HarmonyWorker(Settings settings,Func<double> clock,string script):this(settings,clock,cancel=>new V8HarmonyEvaluator(cancel,script)){}
    internal HarmonyWorker(Settings settings,Func<double> clock,Func<Func<bool>,IHarmonyEvaluator> factory)
    {
        this.clock=clock;this.factory=factory;inbox=new(Configuration(settings),new([]));
        thread=new Thread(Run){IsBackground=true,Name="Piano harmony"};thread.Start();
    }
    static string Configuration(Settings s)=>JsonSerializer.Serialize(new{boundary=s.ChordBoundary,tonic=s.ModeTonic,key=s.HarmonyKey=="Auto"?"":s.HarmonyKey,nashville=s.NashvilleNumbers,numberKey=s.NashvilleKey,minor=s.NashvilleMinor});
    public HarmonySnapshot Snapshot
    {
        get{if(disposed)return Waiting;if(Volatile.Read(ref failure) is { } fault)return fault;var current=Volatile.Read(ref inbox);var value=Volatile.Read(ref published);return ReferenceEquals(value?.Owner,current)?value.Value:Waiting;}
    }
    public HarmonyTiming Timing=>Volatile.Read(ref timing) with {Recoveries=Volatile.Read(ref recoveries),Running=thread.IsAlive&&!disposed};
    // Only the UI producer accesses producerState. Replacement makes stale publication unobservable,
    // even when invalidation races between the worker's final check and its reference assignment.
    public void Configure(Settings settings){if(!disposed)Volatile.Write(ref inbox,new(Configuration(settings),Volatile.Read(ref inbox).Stream));}
    public void Reset(){if(disposed)return;producerState.Reset();Volatile.Write(ref inbox,new(Volatile.Read(ref inbox).Configuration,new([])));}
    public void Push(int data,double time)
    {
        if(disposed)return;producerState.Observe(data);var current=Volatile.Read(ref inbox);var stream=current.Stream;
        if(Interlocked.Increment(ref stream.Count)>Capacity){
            Interlocked.Decrement(ref stream.Count);Interlocked.Increment(ref recoveries);
            Volatile.Write(ref inbox,new(current.Configuration,new(producerState.Restore().ToArray())));return;
        }
        stream.Events.Enqueue((data,time));
    }
    void Run()
    {
        Inbox? applied=null;var samples=new Queue<double>();long count=0;double total=0,worst=0;
        try{
            using var evaluator=factory(()=>disposed);
            while(!disposed){
                var current=Volatile.Read(ref inbox);var stream=current.Stream;var events=new List<object>();double now=clock();
                if(!ReferenceEquals(current,applied)){
                    if(!ReferenceEquals(stream,applied?.Stream)){evaluator.Reset(current.Configuration);foreach(int data in stream.Seed)events.Add(new{data,time=now});}
                    else evaluator.Configure(current.Configuration);
                    applied=current;
                }
                // Bound each batch even when the producer continues filling during a drain.
                for(int i=0;i<Capacity&&stream.Events.TryDequeue(out var item);i++){Interlocked.Decrement(ref stream.Count);events.Add(new{data=item.Data,time=Math.Min(now,item.Time)});}
                var watch=Stopwatch.StartNew();var result=evaluator.Advance(JsonSerializer.Serialize(events),now);double ms=watch.Elapsed.TotalMilliseconds;
                count++;total+=ms;worst=Math.Max(worst,ms);samples.Enqueue(ms);if(samples.Count>1200)samples.Dequeue();
                if(!disposed&&ReferenceEquals(current,Volatile.Read(ref inbox)))Volatile.Write(ref published,new(current,result));
                if(count%20==1){var sorted=samples.Order().ToArray();Volatile.Write(ref timing,new(count,total/count,sorted[(int)((sorted.Length-1)*.95)],worst,recoveries,true));}
                int wait=Math.Max(1,50-(int)watch.ElapsedMilliseconds);Thread.Sleep(wait);
            }
        }catch(Exception e){
            if(!disposed)Volatile.Write(ref failure,new(){Status="Analysis unavailable · "+e.GetType().Name});
        }
    }
    public void Dispose(){if(disposed)return;disposed=true;thread.Join(750);}
}
