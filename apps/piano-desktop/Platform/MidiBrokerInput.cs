using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Principal;
using Arsenal.Piano.Core;

namespace Arsenal.Piano.Platform;

/// <summary>Disposable visual subscription. Only the separate helper owns WinMM input.</summary>
public sealed class MidiBrokerInput : IMidiInputSession
{
    sealed record State(MidiQueue Queue,int Generation,bool Listening,MidiHostReply? Remote,
        bool Online,long Received,long NoteOns,string? Error);
    sealed record Work(string Operation,string? Device,int Data,TaskCompletionSource<bool> Done);
    readonly MidiHostEndpoint endpoint;
    readonly BlockingCollection<Work> commands=new(32);
    readonly CancellationTokenSource stop=new();
    readonly Thread worker;
    readonly object streamGate=new();
    State state=new(new(),0,false,null,false,0,0,null);
    NamedPipeClientStream? pipe;
    bool initialized,disposed;
    long requestId,sequence;
    int serverProcessId;
    public MidiBrokerInput(MidiHostEndpoint endpoint)
    {
        this.endpoint=endpoint;
        worker=new Thread(Run){IsBackground=true,Name="Piano MIDI subscription"};worker.Start();
    }
    State Current=>Volatile.Read(ref state);
    public MidiQueue Queue=>Current.Queue;
    public int Generation=>Current.Generation;
    public bool Listening=>Current.Listening;
    public MidiEndpoint? Retained=>Current.Remote?.Retained;
    public bool NeedsReconnect=>Current.Remote?.NeedsReconnect==true||(!Current.Online&&Current.Remote!=null);
    public long Received=>Current.Received;
    public long NoteOnsReceived=>Current.NoteOns;
    public MidiDriverCounts DriverCalls=>Current.Remote?.Calls??new();
    public int HostProcessId=>Current.Remote?.ProcessId??0;
    public string? HostInstance=>Current.Remote?.Instance;
    public string Status
    {
        get{
            var s=Current;
            if(s.Error!=null)return "Persistent MIDI · "+s.Error;
            if(!s.Online)return "Persistent MIDI · disconnected";
            string detail=s.Listening?$"Listening · {s.Remote?.Retained?.Name}":s.Remote?.Retained==null?"No input retained":
                s.Remote.NeedsReconnect?"Device changed · reconnect or release":$"Paused · {s.Remote.Retained.Name} kept ready";
            return $"{detail}\nMIDI helper {s.Remote?.ProcessId} stays open when this window closes";
        }
    }
    public MidiEndpoint[] Catalog()
    {
        if(!initialized){initialized=true;Request("hello");}
        return Current.Remote?.Catalog??[]; // After loss, polling cannot launch/reopen anything.
    }
    public void Connect(MidiEndpoint device){if(device.Id<0){Pause();return;}Request("connect",device.Identity);}
    public void Resume(MidiEndpoint device)=>Request("resume",device.Identity);
    public void RetryAttach(){initialized=true;Request("hello");}
    public void Pause(){if(Current.Online)Request("pause");else ClearLocal(Current.Error);}
    public void Release()=>Request("release",Retained?.Identity);
    public void StopHost()=>Request("stop",Retained?.Identity);
    internal void InjectForTest(int data)=>Request("simulate",null,data);
    public void ObserveCatalog(IEnumerable<MidiEndpoint> devices){} // The owner observes its own authoritative catalog.
    void Request(string operation,string? device=null,int data=0)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if(!commands.TryAdd(new(operation,device,data,done)))throw new IOException("MIDI control queue is busy.");
        // Control calls are bounded. Native driver work already entered in the helper
        // cannot be cancelled safely; a lost response is an unknown outcome, never retry permission.
        try{done.Task.WaitAsync(TimeSpan.FromSeconds(8)).GetAwaiter().GetResult();}
        catch(TimeoutException){done.TrySetCanceled();ClosePipe();throw new IOException("MIDI operation did not acknowledge. Its outcome is unknown; do not repeat until helper status is available.");}
    }
    void Run()
    {
        try{
            while(!stop.IsCancellationRequested){
                Work? work=null;
                commands.TryTake(out work,Current.Online?(Listening?4:100):100,stop.Token);
                if(work?.Done.Task.IsCompleted==true)continue; // An expired queued command must never execute later.
                if(work==null&&!Current.Online)continue;
                try{
                    string operation=work?.Operation??"poll";
                    if(pipe==null){
                        if(operation is not ("hello" or "connect" or "release" or "stop"))throw new IOException("MIDI helper unavailable. Press Connect input to recover explicitly.");
                        ConnectPipe(operation is "hello" or "connect");
                    }
                    if(operation!="hello"){
                        var remote=Current.Remote!;
                        var reply=Exchange(new(MidiHostProtocol.Version,++requestId,operation,remote.Instance,remote.Generation,work?.Device,work?.Data??0));
                        Apply(reply,operation);
                        if(reply.Error!=null){work?.Done.TrySetException(new IOException(reply.Error));continue;}
                        if(operation=="stop"){ClosePipe();ClearLocal("MIDI helper stopped. Connect input starts a new owner.");}
                    }
                    work?.Done.TrySetResult(true);
                }catch(Exception e){
                    ClosePipe();ClearLocal("Helper connection lost: "+e.Message+" Reconnect explicitly when ready.");
                    work?.Done.TrySetException(new IOException(Current.Error,e));
                    while(commands.TryTake(out var pending))pending.Done.TrySetException(new IOException("MIDI connection lost; queued action was not retried."));
                }
            }
        }catch(OperationCanceledException){}
        finally{
            ClosePipe();ClearLocal("MIDI subscription closed");
            while(commands.TryTake(out var pending))pending.Done.TrySetException(new ObjectDisposedException(nameof(MidiBrokerInput)));
        }
    }
    void ConnectPipe(bool allowStart)
    {
        bool TryConnect(int timeout)
        {
            var candidate=new NamedPipeClientStream(".",endpoint.PipeName,PipeDirection.InOut,
                PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,TokenImpersonationLevel.Identification);
            try{
                candidate.ConnectAsync(timeout,stop.Token).GetAwaiter().GetResult();
                serverProcessId=MidiHostProcess.VerifyServer(candidate);
                lock(streamGate){stop.Token.ThrowIfCancellationRequested();pipe=candidate;}return true;
            }catch(TimeoutException){candidate.Dispose();return false;}
            catch{candidate.Dispose();throw;}
        }
        if(!TryConnect(200)){
            if(allowStart&&!endpoint.OwnerExists()){
                stop.Token.ThrowIfCancellationRequested();endpoint.StartHost?.Invoke();
            }
            if(!TryConnect(2500))throw new IOException("MIDI helper is busy or unavailable; no direct device fallback was attempted.");
        }
        sequence=0;
        var hello=Exchange(new(MidiHostProtocol.Version,++requestId,"hello"));
        if(hello.Error!=null)throw new IOException(hello.Error);
        Apply(hello,"hello");initialized=true;
    }
    MidiHostReply Exchange(MidiHostRequest request)
    {
        var stream=pipe??throw new IOException("MIDI pipe is closed.");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);deadline.CancelAfter(3000);
        MidiHostProtocol.Write(stream,request,deadline.Token).GetAwaiter().GetResult();
        var reply=MidiHostProtocol.Read<MidiHostReply>(stream,deadline.Token).GetAwaiter().GetResult();
        if(reply.Version!=MidiHostProtocol.Version||reply.Id!=request.Id||reply.ClockFrequency!=Stopwatch.Frequency||
            string.IsNullOrEmpty(reply.Instance)||reply.ProcessId!=serverProcessId||reply.Catalog==null||reply.Catalog.Length>128||
            reply.Events==null||reply.Events.Length>MidiHostProtocol.MaximumBatch||reply.Calls==null||
            (request.Operation!="hello"&&reply.Instance!=request.Instance))throw new InvalidDataException("Invalid MIDI helper response.");
        return reply;
    }
    void Apply(MidiHostReply reply,string operation)
    {
        var old=Current;
        bool changed=old.Remote?.Instance!=reply.Instance||old.Remote.Generation!=reply.Generation||old.Listening!=reply.Listening;
        var queue=changed?new MidiQueue():old.Queue;int generation=changed?unchecked(old.Generation+1):old.Generation;
        if((changed&&(old.Listening||old.Queue.Overflowed))||reply.Lost)queue.Invalidate();
        long received=old.Received,notes=old.NoteOns;
        foreach(var p in reply.Events){
            if(p.Sequence!=sequence+1||p.Generation!=reply.Generation||!reply.Listening||!double.IsFinite(p.Time))
                throw new InvalidDataException("MIDI event sequence or subscription changed unexpectedly.");
            sequence=p.Sequence;received++;if((p.Data&240)==0x90&&((p.Data>>16)&127)>0)notes++;
            if(!queue.Enqueue(new(p.Data,p.Time,generation)))throw new IOException("Local MIDI queue overflowed; subscription must reconnect.");
        }
        Volatile.Write(ref state,new(queue,generation,reply.Listening,reply,true,received,notes,reply.Error??(operation=="poll"?old.Error:null)));
    }
    void ClearLocal(string? error)
    {
        var old=Current;var queue=new MidiQueue();if(old.Listening||old.Queue.Overflowed)queue.Invalidate();
        Volatile.Write(ref state,new(queue,unchecked(old.Generation+1),false,old.Remote,false,old.Received,old.NoteOns,error));
    }
    void ClosePipe(){lock(streamGate){pipe?.Dispose();pipe=null;}}
    public void Dispose()
    {
        if(disposed)return;disposed=true;stop.Cancel();ClosePipe();
        // No synchronous UI join and no helper kill. EOF detaches this subscriber.
    }
}
