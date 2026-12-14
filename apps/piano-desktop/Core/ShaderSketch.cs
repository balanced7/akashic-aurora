using System.Text.Json;
namespace Arsenal.Piano.Core;
public sealed record ShaderSketch(int Version,string Mode,string Editor,string Running,string Graph,string Source,string[] Chain,Dictionary<string,int> Dials)
{
    public static ShaderSketch Parse(string json){
        if(json.Length>1_048_576)throw new InvalidDataException("Sketch exceeds 1 MiB");
        var value=JsonSerializer.Deserialize<ShaderSketch>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Empty sketch");
        if(value.Version!=1)throw new InvalidDataException("Unsupported sketch version");
        if(value.Mode is not ("shader" or "graph")||value.Editor==null||value.Running==null||value.Graph==null||value.Source==null||value.Chain==null||value.Dials==null)throw new InvalidDataException("Incomplete sketch");
        if(value.Editor.Length>262144||value.Running.Length>262144||value.Graph.Length>262144||value.Chain.Length>32||value.Chain.Any(x=>string.IsNullOrWhiteSpace(x))||value.Dials.Count>32)throw new InvalidDataException("Sketch exceeds editor limits");
        return value;
    }
}
