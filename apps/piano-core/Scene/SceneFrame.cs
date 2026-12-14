using System.Text.Json;
namespace Arsenal.Piano.Core;

// Collection transport: material sources here are desktop GLSL, not portable shaders.
// Initial assets contain all fields; nativeFrame omits static metadata and unchanged buffers.
public sealed class SceneFrame
{
    public string Chord {get;set;}="";public Dictionary<string,CameraPose> Views {get;set;}=[];public string Name {get;set;}="";public List<NativeMeshData> Meshes {get;set;}=[];public List<TextureData> Textures {get;set;}=[];public List<LightData> Lights {get;set;}=[];
}
public sealed class NativeMeshData
{
    public int Id {get;set;}public string Name {get;set;}="";public bool Visible {get;set;}public float[] Matrix {get;set;}=[];public List<AttributeData> Attributes {get;set;}=[];
    public int Count {get;set;}=1;public int Start {get;set;}public int DrawCount {get;set;}public int Order {get;set;}public int Side {get;set;}
    public int Blending {get;set;}public int BlendSrc {get;set;}public int BlendDst {get;set;}public int BlendEquation {get;set;}public int? BlendSrcAlpha {get;set;}public int? BlendDstAlpha {get;set;}public int? BlendEquationAlpha {get;set;}public bool Premultiplied {get;set;}
    public bool Transparent {get;set;}public bool Additive {get;set;}public bool DepthWrite {get;set;}public bool DepthTest {get;set;}public bool Transmission {get;set;}
    public Dictionary<string,JsonElement> Uniforms {get;set;}=[];public string VertexShader {get;set;}="";public string FragmentShader {get;set;}="";
    public string Mode {get;set;}="triangles";public uint[]? Indices {get;set;}public int Vertices {get;set;}
}
public sealed class AttributeData {public string Name {get;set;}="";public int Size {get;set;}public int Divisor {get;set;}public float[] Data {get;set;}=[];}
public sealed class LightData {public string Type {get;set;}="";public float[] Color {get;set;}=[];public float[] Position {get;set;}=[];public float[] Target {get;set;}=[];public float[]? Ground {get;set;}public float Distance {get;set;}public float Decay {get;set;}public float Angle {get;set;}public float Penumbra {get;set;}}
public sealed class TextureData {public int Id {get;set;}public int Width {get;set;}public int Height {get;set;}public bool Srgb {get;set;}public bool Flip {get;set;}public bool Repeat {get;set;}public bool Nearest {get;set;}public int MinFilter {get;set;}=1006;public bool Mipmaps {get;set;}public float Anisotropy {get;set;}=1;public bool Float {get;set;}public int Channels {get;set;}=4;public float[]? Data {get;set;}public string? Png {get;set;}public JsonElement Commands {get;set;}}

public sealed class CameraPose {public float[] From {get;set;}=[];public float[] Target {get;set;}=[];public float Fov {get;set;}=32;public float FitAspect {get;set;}=1.65f;}
