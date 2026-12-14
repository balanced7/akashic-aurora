using System.Diagnostics;

namespace Arsenal.Piano.Core;

/// <summary>Single serialized owner; client detach never disposes its physical input.</summary>
public sealed class MidiInputOwner : IDisposable
{
    readonly MidiInputSession input;
    readonly Func<MidiEndpoint[]> enumerate;
    readonly Func<MidiDriverCounts> counts;
    readonly Func<double> clock;
    readonly Action<string> trace;
    readonly Action<int>? simulate;
    MidiEndpoint[] catalog=[];
    bool attached;
    double refreshed=double.NegativeInfinity;
    long sequence;
    public string Instance {get;}=Guid.NewGuid().ToString("N");
    public bool StopRequested {get;private set;}
    public MidiEndpoint? Retained=>input.Retained;

    public MidiInputOwner(IMidiInputDriver driver,Func<double> clock,Func<MidiEndpoint[]> enumerate,
        Func<MidiDriverCounts> counts,Action<string>? trace=null,Action<int>? simulate=null)
    {
        input=new(driver,clock);this.clock=clock;this.enumerate=enumerate;this.counts=counts;
        this.trace=trace??(_=>{});this.simulate=simulate;
    }
    void Refresh()
    {
        var next=enumerate();
        if(next.Length>128)throw new IOException("MIDI catalog exceeds the supported device limit.");
        if(!catalog.SequenceEqual(next)){catalog=next;input.ObserveCatalog(catalog);}
        refreshed=clock();
    }
    public MidiHostReply Execute(MidiHostRequest command)
    {
        string? error=null;bool lost=false;
        try{
            if(command.Version!=MidiHostProtocol.Version)throw new IOException("MIDI helper protocol is incompatible; release and stop the older helper before upgrading.");
            if(command.Id<=0)throw new IOException("Invalid MIDI command ID.");
            if(command.Operation=="hello"){
                if(attached)throw new IOException("MIDI helper already has a visualizer attached.");
                Refresh();input.Pause();sequence=0;attached=true;trace("client attached");
            }else{
                if(!attached||command.Instance!=Instance)throw new IOException("Stale MIDI owner instance.");
                bool control=command.Operation is "connect" or "resume" or "pause" or "release" or "stop" or "simulate";
                if(!control&&command.Operation!="poll")throw new IOException("Unknown MIDI command.");
                if(control&&command.Generation!=input.Generation)throw new IOException("MIDI state changed; inspect status and retry the action.");
                if((command.Operation is "release" or "stop")&&command.Device!=input.Retained?.Identity)
                    throw new IOException("Retained MIDI device changed; inspect status before releasing it.");
                if(command.Operation is "connect" or "resume"){
                    if(string.IsNullOrEmpty(command.Device)||command.Device.Length>512)throw new IOException("Invalid MIDI device identity.");
                    Refresh();
                    var device=MidiEndpoint.Unique(catalog,command.Device)??throw new IOException("MIDI device is missing or ambiguous.");
                    if(command.Operation=="resume"&&(input.NeedsReconnect||input.Retained?.Identity!=device.Identity))
                        throw new IOException("MIDI helper has no ready retained input. Press Connect input when ready.");
                    input.Connect(device);
                }else if(command.Operation=="pause")input.Pause();
                else if(command.Operation=="release")input.Release();
                else if(command.Operation=="stop"){input.Release();StopRequested=true;}
                else if(command.Operation=="simulate"){
                    if(simulate==null)throw new IOException("Synthetic input is disabled in this helper.");
                    simulate(command.Data);
                }else if(clock()-refreshed>=1)Refresh();
                if(control)trace($"command {command.Id} {command.Operation}; generation {input.Generation}");
            }
        }catch(Exception e){error=e.Message;trace($"command {command.Id} {command.Operation} failed: {error}");}
        if(input.Queue.Overflowed){input.Pause();lost=true;error="MIDI delivery overflowed. Local notes cleared; press Connect input to resume.";trace("input overflow; subscription paused");}
        var events=new List<MidiDelivery>();
        while(events.Count<MidiHostProtocol.MaximumBatch&&input.Queue.TryRead(out var p))
            if(input.Listening&&p.Generation==input.Generation)events.Add(new(++sequence,p.Data,p.Time,p.Generation));
        return new(MidiHostProtocol.Version,command.Id,Instance,Environment.ProcessId,Stopwatch.Frequency,
            input.Generation,input.Listening,input.Retained,input.NeedsReconnect,counts(),catalog,events.ToArray(),lost,error);
    }
    public void Detach(){input.Pause();attached=false;sequence=0;trace("client detached; input retained");}
    public void Dispose()=>input.Dispose();
}
