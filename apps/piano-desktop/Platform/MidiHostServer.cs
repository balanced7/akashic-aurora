using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Arsenal.Piano.Core;

namespace Arsenal.Piano.Platform;

public sealed record MidiHostEndpoint(string PipeName,string MutexName,Action? StartHost=null)
{
    internal static string LogonSid()
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Windows MIDI helper requires Windows.");
        return MidiHostProcess.CurrentProcessLogonSid();
    }
    public static MidiHostEndpoint Current()
    {
        string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(LogonSid())))[..24];
        string name="arsenal-piano-midi-"+key;
        return new(name,@"Local\"+name,()=>{
            var info=new ProcessStartInfo(Environment.ProcessPath??throw new IOException("No executable path.")){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            info.ArgumentList.Add("--midi-host");
            MidiHostProcess.Start(info);
        });
    }
    internal bool OwnerExists()
    {
        if(Mutex.TryOpenExisting(MutexName,out var guard)){guard.Dispose();return true;}
        return false;
    }
}

public sealed class MidiLifecycleLog
{
    readonly string path;
    public MidiLifecycleLog(string root){Directory.CreateDirectory(root);path=Path.Combine(root,"midi-host.jsonl");}
    public void Write(string message)
    {
        // Control operations only, never called from a native MIDI callback.
        try{
            if(File.Exists(path)&&new FileInfo(path).Length>2_000_000)File.Move(path,path+".previous",true);
            File.AppendAllText(path,JsonSerializer.Serialize(new{utc=DateTimeOffset.UtcNow,ticks=Stopwatch.GetTimestamp(),pid=Environment.ProcessId,message})+"\n");
        }catch(IOException){}catch(UnauthorizedAccessException){} // Logging cannot strand a native handle.
    }
}

public static class MidiHostServer
{
    public static int RunWindows()
    {
        var endpoint=MidiHostEndpoint.Current();
        var log=new MidiLifecycleLog(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Arsenal Piano","MidiHost"));
        return Run(endpoint,()=>{
            var driver=new WindowsMidi.InputDriver(log.Write);
            return new(driver,()=>WindowsMidi.Now,()=>WindowsMidi.Inputs().Where(d=>d.Id>=0).Select(d=>d.Endpoint).ToArray(),()=>driver.Counts,log.Write);
        },log.Write);
    }
    public static int Run(MidiHostEndpoint endpoint,Func<MidiInputOwner> createOwner,Action<string>? trace=null,CancellationToken cancel=default)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
        // Own this guard on this thread until all serving/cleanup ends. It is never
        // tied to a visualizer PID, its cancellation token or its window lifetime.
        using var singleton=new Mutex(true,endpoint.MutexName,out bool created);
        if(!created){trace?.Invoke("owner already running; duplicate helper exits without creating a driver");return 2;}
        try{
            using var owner=createOwner();
            trace?.Invoke($"host started; instance={owner.Instance}; build={typeof(MidiHostServer).Module.ModuleVersionId}; executable={Environment.ProcessPath}; hardware ownership independent of visualizer");
            Serve(endpoint,owner,trace??(_=>{}),cancel).GetAwaiter().GetResult();
            trace?.Invoke("host stopped after explicit release");return 0;
        }finally{singleton.ReleaseMutex();}
    }
    static async Task Serve(MidiHostEndpoint endpoint,MidiInputOwner owner,Action<string> trace,CancellationToken cancel)
    {
        string logon=MidiHostEndpoint.LogonSid();
        // Keep the first pipe instance alive even between subscribers. A rejected
        // packet must not dispose the physical owner or vacate the pipe namespace.
        using var pipe=new NamedPipeServerStream(endpoint.PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly|PipeOptions.FirstPipeInstance,65536,65536);
        while(!owner.StopRequested&&!cancel.IsCancellationRequested){
            bool attached=false,connected=false;
            try{
                await pipe.WaitForConnectionAsync(cancel).ConfigureAwait(false);
                connected=true;
                trace("client pipe connected");
                var hello=await Read(pipe,cancel).ConfigureAwait(false);
                // CurrentUserOnly checks account/elevation. The logon SID additionally
                // excludes other logon sessions of that account. Authenticate before
                // any command can enumerate devices or touch the retained owner.
                pipe.RunAsClient(()=>{
                    if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException();
                    if(!string.Equals(MidiHostProcess.ImpersonatedLogonSid(),logon,StringComparison.Ordinal))
                        throw new UnauthorizedAccessException("MIDI client belongs to a different logon.");
                });
                if(hello.Operation!="hello")throw new InvalidDataException("MIDI handshake required.");
                var reply=owner.Execute(hello);attached=reply.Error==null;
                await Write(pipe,reply,cancel).ConfigureAwait(false);
                // DisconnectNamedPipe can discard unread replies. Give the peer a
                // bounded opportunity to read a rejection and close; execute nothing else.
                if(!attached){await WaitForPeerClose(pipe,cancel).ConfigureAwait(false);continue;}
                long last=hello.Id;
                while(!owner.StopRequested){
                    var request=await Read(pipe,cancel).ConfigureAwait(false);
                    if(request.Id<=last||request.Operation=="hello")throw new InvalidDataException("Invalid MIDI command sequence.");
                    last=request.Id;reply=owner.Execute(request);
                    await Write(pipe,reply,cancel).ConfigureAwait(false);
                    if(owner.StopRequested)await WaitForPeerClose(pipe,cancel).ConfigureAwait(false);
                }
            }catch(Exception error)when(error is IOException or InvalidDataException or OperationCanceledException or JsonException or UnauthorizedAccessException or System.Security.SecurityException or System.ComponentModel.Win32Exception){trace("client transport ended: "+error.Message);}
            finally{
                if(attached)owner.Detach();
                // EOF marks PipeStream Broken and IsConnected becomes false. It
                // still requires Disconnect before another WaitForConnection.
                if(connected)pipe.Disconnect();
            }
        }
    }
    static async Task WaitForPeerClose(Stream stream,CancellationToken cancel)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(3000);
        await stream.ReadAsync(new byte[1],deadline.Token).ConfigureAwait(false);
    }
    static async Task<MidiHostRequest> Read(Stream stream,CancellationToken cancel)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(3000);
        return await MidiHostProtocol.Read<MidiHostRequest>(stream,deadline.Token).ConfigureAwait(false);
    }
    static async Task Write(Stream stream,MidiHostReply reply,CancellationToken cancel)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancel);deadline.CancelAfter(3000);
        await MidiHostProtocol.Write(stream,reply,deadline.Token).ConfigureAwait(false);
    }
}
