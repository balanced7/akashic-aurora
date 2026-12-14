using Arsenal.Piano.Core;
using System.Buffers.Binary;

static class MidiOwnerChecks
{
    internal sealed class Driver : IMidiInputDriver
    {
        public int Opens, Starts, Stops, Closes;
        public bool FailClose;
        public Action<int,double>? Receive;
        public IMidiInputPort Open(MidiEndpoint device, Action<int,double> receive)
        {
            Opens++; Receive=receive; return new Port(this);
        }
        sealed class Port(Driver d) : IMidiInputPort
        {
            public void Start()=>d.Starts++;
            public void Dispose(){d.Stops++;if(d.FailClose)throw new IOException("close failed");d.Closes++;}
        }
        public MidiDriverCounts Counts=>new(Opens,Starts,Stops,Closes);
    }
    static void Check(bool value,string why){if(!value)throw new Exception(why);}
    static readonly MidiEndpoint keyboard=new(0,"Test keyboard","fake:keyboard");
    sealed class Rig : IDisposable
    {
        public readonly Driver Driver=new();
        public double Time=1;
        public MidiEndpoint[] Devices=[keyboard];
        public readonly MidiInputOwner Owner;
        public MidiHostReply Reply;
        long id;
        public Rig(){Owner=new(Driver,()=>Time,()=>Devices,()=>Driver.Counts);Reply=Owner.Execute(new(1,++id,"hello"));}
        public MidiHostReply Call(string op,string? device=null){Reply=Owner.Execute(new(1,++id,op,Reply.Instance,Reply.Generation,device??(op is "release" or "stop"?Reply.Retained?.Identity:keyboard.Identity)));return Reply;}
        public void Attach(){Reply=Owner.Execute(new(1,++id,"hello"));}
        public void Emit(int count=1){for(int i=0;i<count;i++)Driver.Receive?.Invoke(NoteEngine.Pack(0x90,60,100),Time+.01);}
        public void Dispose(){Driver.FailClose=false;Owner.Dispose();}
    }
    public static void Register(Action<string,Action> test)
    {
        test("MIDI owner survives visual client exit",()=>{
            using var r=new Rig();r.Call("connect");string instance=r.Reply.Instance;
            for(int i=0;i<100;i++){r.Emit();r.Owner.Detach();r.Emit();r.Time+=1;r.Attach();r.Call("resume");Check(r.Reply.Instance==instance&&r.Reply.Events.Length==0,"Old input replayed or owner replaced");}
            Check(r.Driver.Counts==new MidiDriverCounts(1,1,0,0),"Client exit crossed driver lifetime");
            r.Call("release");Check(r.Driver.Counts==new MidiDriverCounts(1,1,1,1),"Explicit release did not close once");
        });
        test("MIDI owner startup resume never opens a new physical port",()=>{
            using var r=new Rig();Check(r.Call("resume").Error!=null&&r.Driver.Opens==0,"Startup opened hardware");
            Check(r.Call("connect").Error==null&&r.Driver.Opens==1,"Explicit connect did not open");
        });
        test("MIDI owner rejects stale instance generation and device release",()=>{
            using var r=new Rig();r.Call("connect");var current=r.Reply;
            foreach(var request in new[]{new MidiHostRequest(1,100,"release","retired",current.Generation,keyboard.Identity),new(1,101,"release",current.Instance,current.Generation-1,keyboard.Identity),new(1,102,"release",current.Instance,current.Generation,"wrong")})
                Check(r.Owner.Execute(request).Error!=null,"Stale command accepted");
            Check(r.Driver.Closes==0,"Stale command closed the device");
        });
        test("MIDI owner failed release stays alive and blocks replacement",()=>{
            using var r=new Rig();r.Call("connect");r.Driver.FailClose=true;
            Check(r.Call("stop").Error!=null&&!r.Owner.StopRequested&&r.Owner.Retained!=null,"Failed shutdown abandoned owner");
            r.Devices=[keyboard,new(1,"Other","fake:other")];Check(r.Call("connect","fake:other").Error!=null&&r.Driver.Opens==1,"Replacement opened after failed release");
            r.Driver.FailClose=false;Check(r.Call("stop").Error==null&&r.Owner.StopRequested&&r.Driver.Closes==1,"Stop retry failed");
        });
        test("MIDI owner catalog reindex keeps port and disappearance latches",()=>{
            using var r=new Rig();r.Call("connect");r.Devices=[keyboard with{Id=3}];r.Time=3;r.Call("poll");
            Check(r.Reply.Listening&&r.Reply.Retained?.Id==3&&r.Driver.Opens==1,"Reindex reopened port");
            r.Devices=[];r.Time=5;r.Call("poll");Check(!r.Reply.Listening&&r.Reply.NeedsReconnect,"Disappearance not latched");
            r.Devices=[keyboard];Check(r.Call("resume").Error!=null&&r.Driver.Opens==1,"Startup reopened invalidated input");
            Check(r.Call("connect").Error==null&&r.Driver.Opens==2,"Explicit recovery failed");
        });
        test("MIDI owner overflow pauses subscription while retaining input",()=>{
            using var r=new Rig();r.Call("connect");r.Emit(5000);r.Call("poll");
            Check(r.Reply.Lost&&!r.Reply.Listening&&r.Reply.Events.Length==0&&r.Driver.Closes==0,"Overflow was silent or closed input");
            r.Call("connect");r.Emit();r.Call("poll");Check(r.Reply.Events.Length==1&&r.Driver.Opens==1,"Fresh subscription failed");
        });
        test("MIDI protocol frames roundtrip and reject truncation and oversize",()=>{
            using var stream=new MemoryStream();var request=new MidiHostRequest(1,1,"hello");
            MidiHostProtocol.Write(stream,request,default).GetAwaiter().GetResult();stream.Position=0;
            Check(MidiHostProtocol.Read<MidiHostRequest>(stream,default).GetAwaiter().GetResult()==request,"Roundtrip changed command");
            foreach(var bytes in new[]{new byte[]{1,0,0,0},new byte[]{1,2},new byte[]{0,0,1,0,0}}){
                using var bad=new MemoryStream(bytes);bool failed=false;try{MidiHostProtocol.Read<MidiHostRequest>(bad,default).GetAwaiter().GetResult();}catch(IOException){failed=true;}catch(System.Text.Json.JsonException){failed=true;}
                Check(failed,"Truncated frame accepted");
            }
            byte[] large=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(large,MidiHostProtocol.MaximumFrame+1);
            using var oversized=new MemoryStream(large);bool rejected=false;try{MidiHostProtocol.Read<MidiHostRequest>(oversized,default).GetAwaiter().GetResult();}catch(InvalidDataException){rejected=true;}Check(rejected,"Oversized allocation accepted");
        });
        test("MIDI protocol version and unknown commands cannot open hardware",()=>{
            int enumerated=0;var d=new Driver();using var owner=new MidiInputOwner(d,()=>1,()=>{enumerated++;return [keyboard];},()=>d.Counts);
            Check(owner.Execute(new(99,1,"hello")).Error!=null&&enumerated==0,"Version mismatch enumerated hardware");
            var hello=owner.Execute(new(1,2,"hello"));Check(owner.Execute(new(1,3,"anything",hello.Instance,hello.Generation)).Error!=null&&d.Opens==0,"Unknown command touched hardware");
        });
    }
}
