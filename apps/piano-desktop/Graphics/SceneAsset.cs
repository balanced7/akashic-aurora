using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
namespace Arsenal.Piano.Graphics;
public sealed class SceneAsset
{
    public int Version {get;set;}
    public string Sha256 {get;set;}="";
    public List<MeshData> Meshes {get;set;}=[];
    public static Stream Resource(string suffix)
    {var a=Assembly.GetExecutingAssembly();return a.GetManifestResourceStream(a.GetManifestResourceNames().Single(x=>x.EndsWith(suffix)))!;}
    public static string Text(string suffix){using var r=new StreamReader(Resource(suffix));return r.ReadToEnd();}
    public static SceneAsset Load()
    {using var g=new GZipStream(Resource("crystal.scene.json.gz"),CompressionMode.Decompress);
     var s=JsonSerializer.Deserialize<SceneAsset>(g,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
     if(s.Version!=2||s.Meshes.Count<10)throw new InvalidDataException("Invalid Crystal mesh asset.");return s;}
}
public sealed class MeshData
{
    public string Name {get;set;}="";
    public string Kind {get;set;}="static";
    public bool Lid {get;set;}
    public bool Glass {get;set;}
    public bool Wood {get;set;}
    public string? TexturePng {get;set;}
    public float[] Vertices {get;set;}=[];
    public float[] Matrices {get;set;}=[];
    public float[] Color {get;set;}=[1,1,1];
    public int[] Notes {get;set;}=[];
    public uint[] Indices {get;set;}=[];
    public float Metalness {get;set;}
    public float Roughness {get;set;}
}
