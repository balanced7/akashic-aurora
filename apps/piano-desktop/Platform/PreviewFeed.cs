using Arsenal.Piano.Core;
using System.Text.Json;
namespace Arsenal.Piano.Platform;

public sealed class PreviewFeed : IDisposable
{
    public sealed record Update(VisualPackage? Package,string Error);
    readonly CancellationTokenSource stop=new();
    readonly Task worker;
    readonly string root;
    Update? pending;
    string message="Waiting for the visual builder…";
    int retry;
    public string Message=>Volatile.Read(ref message);
    public PreviewFeed(string root){this.root=Path.GetFullPath(root);worker=Task.Run(Watch);}
    public Update? Take()=>Interlocked.Exchange(ref pending,null);
    public void Retry()=>Interlocked.Increment(ref retry);
    async Task Watch()
    {
        string seen="";int generation=0;
        while(!stop.IsCancellationRequested){
            try{
                if(generation!=Volatile.Read(ref retry)){seen="";generation=Volatile.Read(ref retry);}
                // Status is advisory: a partial/malformed status must not stop package intake.
                try{
                    string status=Path.Combine(root,"build-status.json");
                    if(File.Exists(status)){
                        using var doc=JsonDocument.Parse(ReadSmall(status));
                        if(doc.RootElement.ValueKind==JsonValueKind.Object&&doc.RootElement.TryGetProperty("message",out var value)&&value.ValueKind==JsonValueKind.String)
                            Volatile.Write(ref message,value.GetString()??"");
                        else Volatile.Write(ref message,"Waiting for a complete builder status…");
                    }
                }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){Volatile.Write(ref message,"Waiting for builder status: "+e.Message);}
                string path=Path.Combine(root,"current.json");
                if(File.Exists(path)){
                    string json=ReadSmall(path);
                    if(json!=seen){try{Interlocked.Exchange(ref pending,new(VisualPackage.Read(root,json),""));seen=json;}catch(Exception e){Interlocked.Exchange(ref pending,new(null,e.Message));if(e is not IOException)seen=json;}}
                }
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or InvalidDataException){Volatile.Write(ref message,"Waiting for builder: "+e.Message);}
            try{await Task.Delay(500,stop.Token);}catch(OperationCanceledException){break;}
        }
    }
    static string ReadSmall(string path){if(new FileInfo(path).Length>65536)throw new InvalidDataException("Preview status is too large.");return File.ReadAllText(path);}
    public void Dispose(){stop.Cancel();try{worker.GetAwaiter().GetResult();}catch(Exception e){Volatile.Write(ref message,"Preview feed stopped: "+e.Message);}finally{stop.Dispose();}}
}
