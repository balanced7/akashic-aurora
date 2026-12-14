using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using Arsenal.Piano.Core;
using Arsenal.Piano.Platform;
using Microsoft.Win32.SafeHandles;

// Every endpoint in this file uses a random test namespace and an injected fake
// driver. No test calls Current(), Inputs(), Outputs(), or any WinMM entry point.
static class MidiBrokerChecks
{
    static readonly MidiEndpoint keyboard=new(0,"Fake restart keyboard","fake:restart");
    sealed record Receipt(int Pid,string? Instance,MidiDriverCounts Calls,bool HardwareEnabled=false);
    static double Now=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    // Observing the fake host must not deny its concurrent diagnostic writes.
    static StreamReader OpenControlLog(string path)=>new(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite));
    static void Until(Func<bool> ready,string why,int milliseconds=6000)
    {
        var timer=Stopwatch.StartNew();while(!ready()){if(timer.ElapsedMilliseconds>milliseconds)throw new Exception(why);Thread.Sleep(10);}
    }
    static ProcessStartInfo ChildInfo(params string[] args)
    {
        var info=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        if(Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet",StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        foreach(string arg in args)info.ArgumentList.Add(arg);
        return info;
    }
    static void Save(string path,object value){File.WriteAllText(path+".tmp",JsonSerializer.Serialize(value));File.Move(path+".tmp",path,true);}
    static MidiHostEndpoint Endpoint(string name,Action? start=null)=>new(name,@"Local\"+name,start);
    internal static bool IsChild(string[] args)=>args.Length>0&&args[0].StartsWith("--midi-fake-",StringComparison.Ordinal);
    internal static int RunChild(string[] args)
    {
        string name=args[1],root=args[2];
        try{
            if(args[0]=="--midi-fake-host")return MidiHostServer.Run(Endpoint(name),()=>{
                var driver=new MidiOwnerChecks.Driver();
                var owner=new MidiInputOwner(driver,()=>Now,()=>[keyboard],()=>driver.Counts,
                    message=>File.AppendAllText(Path.Combine(root,"host.log"),message+"\n"),
                    data=>driver.Receive?.Invoke(data,Now));
                Save(Path.Combine(root,"host.json"),new Receipt(Environment.ProcessId,owner.Instance,driver.Counts));
                return owner;
            },message=>File.AppendAllText(Path.Combine(root,"server.log"),message+"\n"));
            if(args[0]!="--midi-fake-client")throw new Exception("Unknown fake child mode");
            Until(()=>File.Exists(Path.Combine(root,"go")),"Parent never released fake client",12000);
            Save(Path.Combine(root,"client-start.json"),new{pipe=name,pid=Environment.ProcessId,logon=MidiHostEndpoint.LogonSid()});
            using var client=new MidiBrokerInput(Endpoint(name,()=>MidiHostProcess.Start(ChildInfo("--midi-fake-host",name,root))));
            var devices=client.Catalog();client.Connect(devices.Single());
            client.InjectForTest(NoteEngine.Pack(0x90,64,100));
            Save(Path.Combine(root,"client.json"),new Receipt(client.HostProcessId,client.HostInstance,client.DriverCalls));
            if(args[3]=="exit")return 0;
            Thread.Sleep(20000);throw new Exception("Parent did not terminate its fake client");
        }catch(Exception error){File.WriteAllText(Path.Combine(root,"child-error-"+Environment.ProcessId+".txt"),error.ToString());return 1;}
    }
    sealed class Rig : IDisposable
    {
        public readonly string Name="arsenal-piano-midi-test-"+Guid.NewGuid().ToString("N");
        public readonly string Root=Path.Combine(Path.GetTempPath(),"ArsenalMidiBroker-"+Guid.NewGuid().ToString("N"));
        readonly List<Process> children=[];
        public int Starts;
        public Rig(){Directory.CreateDirectory(Root);}
        public Process Child(params string[] args){var child=Process.Start(ChildInfo(args))??throw new Exception("No child");children.Add(child);return child;}
        public MidiBrokerInput Client(bool allowStart=true)=>new(Endpoint(Name,allowStart?()=>{Starts++;Child("--midi-fake-host",Name,Root);}:null));
        public Process Host()
        {
            string path=Path.Combine(Root,"host.json");Until(()=>File.Exists(path),"Fake host receipt missing");
            var receipt=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(path))!;
            Check(!receipt.HardwareEnabled,"Hardware test forbidden");
            var known=children.FirstOrDefault(p=>p.Id==receipt.Pid);if(known!=null)return known;
            var host=Process.GetProcessById(receipt.Pid);children.Add(host);return host;
        }
        public NamedPipeClientStream Raw()
        {
            var pipe=new NamedPipeClientStream(".",Name,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,TokenImpersonationLevel.Identification);
            pipe.Connect(4000);return pipe;
        }
        public void Dispose()
        {
            // Stop only process objects created by this random fake rig; never by name.
            foreach(var child in children){try{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}catch(InvalidOperationException){}finally{child.Dispose();}}
        }
    }
    static MidiHostReply Exchange(Stream pipe,MidiHostRequest request)
    {
        using var timeout=new CancellationTokenSource(5000);
        MidiHostProtocol.Write(pipe,request,timeout.Token).GetAwaiter().GetResult();
        return MidiHostProtocol.Read<MidiHostReply>(pipe,timeout.Token).GetAwaiter().GetResult();
    }
    static void VerifyRetained(Rig r,int pid,string? instance)
    {
        using var client=r.Client(false);client.Catalog();
        Check(client.HostProcessId==pid&&client.HostInstance==instance,"Retained owner process changed");
        Check(client.DriverCalls==new MidiDriverCounts(1,1,0,0),"Client boundary changed native lifecycle: "+client.DriverCalls);
        client.Resume(keyboard);Check(!client.Queue.TryRead(out _),"Old notes replayed after attach");
    }
    public static void Register(Action<string,Action> test)
    {
        if(!OperatingSystem.IsWindows())return;
        test("MIDI control-log observation allows concurrent host writes",()=>{
            using var r=new Rig();string path=Path.Combine(r.Root,"host.log");
            File.WriteAllText(path,"client attached\n");
            using var reader=OpenControlLog(path);
            File.AppendAllText(path,"command 2 release; generation 4\n");
            Check(reader.ReadToEnd().Contains("command 2 release;"),"Observer blocked or missed the host write");
        });
        test("MIDI named pipe retains owner across 30 subscriber restarts",()=>{
            using var r=new Rig();int pid;string? instance;
            using(var client=r.Client()){
                client.Catalog();client.Connect(keyboard);pid=client.HostProcessId;instance=client.HostInstance;
                double before=Now;int data=NoteEngine.Pack(0x91,67,99);client.InjectForTest(data);
                Check(client.Queue.TryRead(out var packet)&&packet.Data==data&&packet.Time>=before&&packet.Time<=Now,"Timestamp/data altered in transport");
            }
            for(int i=0;i<30;i++)VerifyRetained(r,pid,instance);
            using var final=r.Client(false);final.Catalog();final.StopHost();Check(r.Host().WaitForExit(5000),"Explicit helper stop did not exit");
        });
        test("MIDI malformed peers cannot close a retained device",()=>{
            using var r=new Rig();int pid;string? instance;
            using(var c=r.Client()){c.Catalog();c.Connect(keyboard);pid=c.HostProcessId;instance=c.HostInstance;}
            foreach(string fault in new[]{"oversize","zero","json","missing-hello","duplicate","reordered","wrong-version","stall"}){
                using(var raw=r.Raw()){
                    if(fault is "oversize" or "zero"){
                        byte[] size=new byte[4];BinaryPrimitives.WriteInt32LittleEndian(size,fault=="zero"?0:MidiHostProtocol.MaximumFrame+1);raw.Write(size);
                    }else if(fault=="json"){raw.Write(new byte[]{1,0,0,0,(byte)'!'});}
                    else if(fault=="missing-hello")MidiHostProtocol.Write(raw,new MidiHostRequest(1,1,"release"),CancellationToken.None).GetAwaiter().GetResult();
                    else if(fault=="wrong-version")Check(Exchange(raw,new(999,1,"hello")).Error!=null,"Wrong protocol accepted");
                    else if(fault!="stall"){
                        var hello=Exchange(raw,new(1,10,"hello"));
                        MidiHostProtocol.Write(raw,new MidiHostRequest(1,fault=="duplicate"?10:9,"release",hello.Instance,hello.Generation,keyboard.Identity),CancellationToken.None).GetAwaiter().GetResult();
                    }
                    if(fault!="wrong-version"){
                        using var deadline=new CancellationTokenSource(5000);
                        try{Check(raw.ReadAsync(new byte[1],deadline.Token).AsTask().GetAwaiter().GetResult()==0,"Rejected peer remained attached: "+fault);}
                        catch(IOException){} // Closed/broken are both valid rejection, cancellation is not.
                    }
                }
                VerifyRetained(r,pid,instance);
            }
        });
        test("MIDI lost release acknowledgement never replays the release",()=>{
            using var r=new Rig();
            using(var c=r.Client()){c.Catalog();c.Connect(keyboard);}
            using(var raw=r.Raw()){
                var hello=Exchange(raw,new(1,1,"hello"));
                MidiHostProtocol.Write(raw,new MidiHostRequest(1,2,"release",hello.Instance,hello.Generation,keyboard.Identity),CancellationToken.None).GetAwaiter().GetResult();
                // Wait for the side effect in a control-only log, deliberately never read its reply.
                Until(()=>{using var reader=OpenControlLog(Path.Combine(r.Root,"host.log"));return reader.ReadToEnd().Contains("command 2 release;");},"Release did not execute");
            }
            using var final=r.Client(false);final.Catalog();
            Check(final.Retained==null&&final.DriverCalls==new MidiDriverCounts(1,1,1,1),"Acknowledgement loss repeated or lost release");
            final.StopHost();
        });
        test("MIDI duplicate owners and busy clients never open a second input",()=>{
            using var r=new Rig();using var first=r.Client();first.Catalog();first.Connect(keyboard);
            var duplicate=r.Child("--midi-fake-host",r.Name,r.Root);Check(duplicate.WaitForExit(5000)&&duplicate.ExitCode==2,"Duplicate owner did not fail closed");
            using var busy=r.Client(false);bool rejected=false;try{busy.Catalog();}catch(IOException){rejected=true;}
            Check(rejected&&first.Listening&&first.DriverCalls==new MidiDriverCounts(1,1,0,0),"Busy subscriber changed ownership");
            first.Dispose();busy.RetryAttach();Check(busy.Catalog().Length==1,"Explicit recovery could not recover an initially empty catalog");
            busy.Resume(keyboard);Check(busy.DriverCalls==new MidiDriverCounts(1,1,0,0),"Recovery reopened input");
        });
        test("MIDI helper loss clears subscription and automatic polling stays inert",()=>{
            using var r=new Rig();using var client=r.Client();client.Catalog();client.Connect(keyboard);
            client.InjectForTest(NoteEngine.Pack(0x90,60,100));var host=r.Host();host.Kill();host.WaitForExit(5000);
            Until(()=>!client.Listening,"Dead helper still listening");
            Check(client.Queue.Overflowed&&!client.Queue.TryRead(out _),"Dead helper left a local note queue");
            for(int i=0;i<20;i++)client.Catalog();Check(r.Starts==1,"Passive polling resurrected helper");
            client.Connect(keyboard);Check(r.Starts==2&&client.Listening&&client.HostProcessId!=host.Id,"Explicit connect failed to create a new owner");
            Check(client.DriverCalls==new MidiDriverCounts(1,1,0,0),"New owner did not open exactly once");
        });
        test("MIDI helper survives client exit and kill-on-close job termination",()=>{
            foreach(string mode in new[]{"exit","kill"}){
                using var r=new Rig();using var job=new TestJob();
                // Establish the fake owner outside the client-only job. The separate
                // launcher test below checks creation under the execution host's jobs.
                using(var prepare=r.Client())prepare.Catalog();
                var client=r.Child("--midi-fake-client",r.Name,r.Root,mode);
                job.Assign(client);File.WriteAllText(Path.Combine(r.Root,"go"),"ready");
                Until(()=>File.Exists(Path.Combine(r.Root,"client.json")),"Fake client never connected; see "+r.Root,12000);
                var receipt=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(Path.Combine(r.Root,"client.json")))!;
                var host=r.Host();Check(host.Id==receipt.Pid,"Child launched unexpected owner");
                if(mode=="exit")Check(client.WaitForExit(5000)&&client.ExitCode==0,"Fake client failed normal exit");
                job.Dispose();Check(client.WaitForExit(5000),"Fake client job did not terminate");
                Check(!host.HasExited,"Helper inherited the dying client job");
                VerifyRetained(r,receipt.Pid,receipt.Instance);
            }
        });
        test("MIDI launcher escapes every job or rejects before owner code executes",()=>{
            using var r=new Rig();using var job=new TestJob();
            var client=r.Child("--midi-fake-client",r.Name,r.Root,"exit");
            job.Assign(client);File.WriteAllText(Path.Combine(r.Root,"go"),"ready");
            Check(client.WaitForExit(12000),"Launcher probe did not complete");
            if(client.ExitCode==0){
                var receipt=JsonSerializer.Deserialize<Receipt>(File.ReadAllText(Path.Combine(r.Root,"client.json")))!;
                var host=r.Host();job.Dispose();Check(!host.HasExited,"New helper died with client job");
                VerifyRetained(r,receipt.Pid,receipt.Instance);
                Console.WriteLine("LAUNCH RECEIPT: independent helper creation verified");
            }else{
                string error=File.ReadAllText(Path.Combine(r.Root,"child-error-"+client.Id+".txt"));
                Check(error.Contains("enclosing Windows job")||error.Contains("mandatory job breakaway"),"Unexpected launcher failure: "+error);
                Check(!File.Exists(Path.Combine(r.Root,"host.json")),"Rejected helper ran owner code");
                Console.WriteLine("LAUNCH RECEIPT: enclosing execution-host job forbids independence; rejected before owner creation. Unrestricted desktop launch remains unverified.");
            }
        });
        test("MIDI helper fails closed under a nested job that forbids full breakaway",()=>{
            using var r=new Rig();using var outer=new TestJob(false);using var inner=new TestJob();
            var client=r.Child("--midi-fake-client",r.Name,r.Root,"exit");
            outer.Assign(client);inner.Assign(client);File.WriteAllText(Path.Combine(r.Root,"go"),"ready");
            Check(client.WaitForExit(12000)&&client.ExitCode==1,"Forbidden parent job did not reject helper launch");
            Check(!File.Exists(Path.Combine(r.Root,"host.json")),"Helper executed inside a dying ancestor job");
        });
    }

    // Isolated test-only job: the client must launch its helper out of this job.
    sealed class TestJob : IDisposable
    {
        readonly SafeFileHandle handle;
        public TestJob(bool allowBreakaway=true)
        {
            handle=CreateJobObject(IntPtr.Zero,null);
            if(handle.IsInvalid)throw new System.ComponentModel.Win32Exception();
            var limits=new ExtendedLimits{Basic=new BasicLimits{Flags=0x2000u|(allowBreakaway?0x800u:0)}}; // KILL_ON_JOB_CLOSE | BREAKAWAY_OK
            if(!SetInformationJobObject(handle,9,ref limits,(uint)Marshal.SizeOf<ExtendedLimits>()))throw new System.ComponentModel.Win32Exception();
        }
        public void Assign(Process process){if(!AssignProcessToJobObject(handle,process.Handle))throw new System.ComponentModel.Win32Exception();}
        public void Dispose()=>handle.Dispose();
        [StructLayout(LayoutKind.Sequential)]struct BasicLimits{public long ProcessTime,JobTime;public uint Flags;public UIntPtr MinimumWorkingSet,MaximumWorkingSet;public uint ActiveProcessLimit;public UIntPtr Affinity;public uint PriorityClass,SchedulingClass;}
        [StructLayout(LayoutKind.Sequential)]struct IoCounters{public ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes;}
        [StructLayout(LayoutKind.Sequential)]struct ExtendedLimits{public BasicLimits Basic;public IoCounters Io;public UIntPtr ProcessMemory,JobMemory,PeakProcessMemory,PeakJobMemory;}
        [DllImport("kernel32",SetLastError=true,CharSet=CharSet.Unicode)]static extern SafeFileHandle CreateJobObject(IntPtr attributes,string? name);
        [DllImport("kernel32",SetLastError=true)]static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref ExtendedLimits info,uint length);
        [DllImport("kernel32",SetLastError=true)]static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
    }
}
