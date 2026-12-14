using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace Arsenal.Piano.Core;

// A published revision is read completely before it can reach the render thread.
// Shader compilation never races a writer modifying files in place.
public sealed class VisualPackage
{
    public sealed record Manifest(int Schema,string Revision,Dictionary<string,string> Files);
    readonly Dictionary<string,byte[]> files;
    public string Revision {get;}
    VisualPackage(string revision,Dictionary<string,byte[]> files){Revision=revision;this.files=files;}
    public static VisualPackage Read(string root,string json)
    {
        var manifest=JsonSerializer.Deserialize<Manifest>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Empty preview manifest.");
        if(manifest.Schema!=1||manifest.Revision==null||!Regex.IsMatch(manifest.Revision,"^[a-zA-Z0-9_-]{1,80}$")||manifest.Files is not {Count:>0 and <=128})throw new InvalidDataException("Invalid preview manifest.");
        string directory=Path.Combine(Path.GetFullPath(root),"revisions",manifest.Revision);
        var contents=new Dictionary<string,byte[]>(StringComparer.Ordinal);long total=0;
        foreach(var (name,sha)in manifest.Files){
            if(!Regex.IsMatch(name,"^(instruments\\.js|collection\\.[a-zA-Z0-9_-]+\\.json(\\.gz)?|fullscreen\\.vert|post\\.frag)$"))throw new InvalidDataException("Unexpected preview asset: "+name);
            string path=Path.Combine(directory,name);long size=new FileInfo(path).Length;
            if(size>64*1024*1024||(total+=size)>256*1024*1024)throw new InvalidDataException("Preview assets exceed the size limit.");
            byte[] bytes=File.ReadAllBytes(path);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Incomplete preview asset: "+name);
            contents.Add(name,bytes);
        }
        foreach(string required in new[]{"instruments.js","collection.catalog.json","fullscreen.vert","post.frag"})if(!contents.ContainsKey(required))throw new InvalidDataException("Missing preview asset: "+required);
        using var catalog=JsonDocument.Parse(contents["collection.catalog.json"]);
        string expected=catalog.RootElement.GetProperty("bundleSha256").GetString()!;
        if(!Convert.ToHexString(SHA256.HashData(contents["instruments.js"])).Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Preview runtime and geometry were built separately.");
        foreach(var instrument in catalog.RootElement.GetProperty("instruments").EnumerateArray())if(!contents.ContainsKey("collection."+instrument.GetProperty("id").GetString()+".json.gz"))throw new InvalidDataException("Preview collection is incomplete.");
        return new(manifest.Revision,contents);
    }
    public Stream Resource(string name)=>files.TryGetValue(name,out var bytes)?new MemoryStream(bytes,false):throw new InvalidDataException("Preview asset missing: "+name);
    public string Text(string name){using var source=Resource(name);using var reader=new StreamReader(source,Encoding.UTF8);return reader.ReadToEnd();}
}
