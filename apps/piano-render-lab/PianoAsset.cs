using Arsenal.Piano.Core;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Arsenal.Piano.RenderLab;

internal sealed record StudyMesh(string Name, float[] Vertices, uint[] Indices, float[] Instances,
    float[] Material, bool Glass, bool Strings, int InstanceCount, int SourceId)
{
    public float[] Glow { get; } = new float[InstanceCount * 4];
    public bool Visible { get; set; } = true;
    public int DrawInstances { get; set; } = InstanceCount;
    public long DynamicRevision { get; set; }
}
internal sealed record StudyTexture(int Width, int Height, float[] Data);

// The current collection export is the source of truth, not the older frozen
// crystal.scene asset. THREE column-major arrays are row-vector matrices when
// copied into System.Numerics. Compose instance * world, then inverse-transpose.
internal sealed class PianoAsset
{
    public List<StudyMesh> Meshes { get; } = [];
    public List<string> Skipped { get; } = [];
    public required StudyTexture Studio { get; init; }
    public required byte[] WoodPng { get; init; }
    public required string Sha256 { get; init; }
    public int Instances => Meshes.Sum(m => m.InstanceCount);
    public long Triangles => Meshes.Sum(m => (long)m.Indices.Length / 3 * m.InstanceCount);

    // The first live D3D slice consumes world/instance motion and key emission.
    // Other attributes (procedural strings, theme masks) remain explicit port work.
    public void ApplyFrame(SceneState scene)
    {
        Span<float> next = stackalloc float[28];
        foreach (var mesh in Meshes)
        {
            var source = scene.Meshes[mesh.SourceId];
            if (source.Definition.Name != mesh.Name || source.State.Count > mesh.InstanceCount)
                throw new InvalidDataException("D3D scene identity/capacity changed without a rebuild.");
            mesh.Visible = source.State.Visible;
            mesh.DrawInstances = source.State.Count;
            var world = Matrix(source.State.Matrix);
            source.Attributes.TryGetValue("instanceMatrix", out var transforms);
            source.Attributes.TryGetValue("aKeyGlow", out var glow);
            bool changed = false;
            for (int i = 0; i < mesh.InstanceCount; i++)
            {
                var model = transforms == null ? world : Matrix(transforms.Data.AsSpan(i * 16, 16)) * world;
                if (!Matrix4x4.Invert(model, out var inverse)) throw new InvalidDataException("Singular animated model");
                var normal = Matrix4x4.Transpose(inverse);
                // Same layout as the initial packed import, without per-frame lists.
                next[0]=model.M11;next[1]=model.M12;next[2]=model.M13;next[3]=model.M14;
                next[4]=model.M21;next[5]=model.M22;next[6]=model.M23;next[7]=model.M24;
                next[8]=model.M31;next[9]=model.M32;next[10]=model.M33;next[11]=model.M34;
                next[12]=model.M41;next[13]=model.M42;next[14]=model.M43;next[15]=model.M44;
                next[16]=normal.M11;next[17]=normal.M12;next[18]=normal.M13;next[19]=0;
                next[20]=normal.M21;next[21]=normal.M22;next[22]=normal.M23;next[23]=0;
                next[24]=normal.M31;next[25]=normal.M32;next[26]=normal.M33;next[27]=0;
                var destination=mesh.Instances.AsSpan(i*28,28);
                if(!next.SequenceEqual(destination)){next.CopyTo(destination);changed=true;}
                for(int c=0;c<3;c++){
                    float value=glow?.Data[i*3+c]??0;
                    if(!float.IsFinite(value))throw new InvalidDataException("Nonfinite key emission");
                    if(mesh.Glow[i*4+c]!=value){mesh.Glow[i*4+c]=value;changed=true;}
                }
            }
            if(changed)mesh.DynamicRevision++;
        }
    }

    static float[] Floats(JsonElement v) => v.EnumerateArray().Select(x => x.GetSingle()).ToArray();
    static float[] Attribute(NativeMeshData m, string name, int size, int divisor, bool optional = false)
    {
        foreach (var a in m.Attributes) if (a.Name == name)
        {
            if (a.Size != size || a.Divisor != divisor)
                throw new InvalidDataException($"Unexpected {name} attribute layout");
            var values = a.Data;
            if (values.Any(v => !float.IsFinite(v))) throw new InvalidDataException($"Nonfinite {name}");
            return values;
        }
        return optional ? [] : throw new InvalidDataException($"Missing {name}");
    }
    internal static Matrix4x4 Matrix(ReadOnlySpan<float> a)
    {
        if (a.Length != 16 || a.ContainsAnyExceptFinite()) throw new InvalidDataException("Invalid transform");
        if (a[3] != 0 || a[7] != 0 || a[11] != 0 || a[15] != 1) throw new InvalidDataException("Non-affine scene transform");
        return new(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8], a[9], a[10], a[11], a[12], a[13], a[14], a[15]);
    }
    static void AddMatrix(List<float> destination, Matrix4x4 m) => destination.AddRange([
        m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
        m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44]);

    public static PianoAsset Load(string path)
    {
        byte[] compressed = File.ReadAllBytes(path);
        using var stream = new MemoryStream(compressed);
        return FromScene(SceneState.ReadCompressed(stream).Asset, Convert.ToHexString(SHA256.HashData(compressed)));
    }

    public static PianoAsset FromScene(SceneFrame scene, string sha256)
    {
        var textures = scene.Textures.ToDictionary(t => t.Id);
        var studio = textures[0]; var data = studio.Data ?? throw new InvalidDataException("Missing studio atlas");
        int width = studio.Width, height = studio.Height;
        if (width != 780 || height != 336 || data.Length != width * height * 4 || data.Any(x => !float.IsFinite(x)))
            throw new InvalidDataException("The studio atlas layout changed; update the explicit shader contract.");
        var result = new PianoAsset
        {
            Studio = new(width, height, data),
            WoodPng = Convert.FromBase64String(textures[4].Png!),
            Sha256 = sha256
        };
        foreach (var m in scene.Meshes)
        {
            string name = m.Name;
            if (!m.Visible || name.StartsWith("Native "))
            { result.Skipped.Add(name); continue; }
            if (m.Mode != "triangles") throw new InvalidDataException($"Unsupported primitive {name}");
            var p = Attribute(m, "position", 3, 0); int vertexCount = p.Length / 3;
            bool strings = m.Attributes.Any(a => a.Name == "aParam");
            var n = Attribute(m, strings ? "aDir" : "normal", 3, 0);
            var uv = Attribute(m, "uv", 2, 0, true);
            var parameters = strings ? Attribute(m, "aParam", 4, 0) : [];
            var colors = strings ? Attribute(m, "aBase", 3, 0) : [];
            if (p.Length % 3 != 0 || n.Length != p.Length || (uv.Length != 0 && uv.Length != vertexCount * 2) ||
                strings && (parameters.Length != vertexCount * 4 || colors.Length != p.Length))
                throw new InvalidDataException($"Attribute cardinality mismatch: {name}");
            var vertices = new float[vertexCount * 16];
            for (int v = 0; v < vertexCount; v++)
            {
                Array.Copy(p, v * 3, vertices, v * 16, 3); Array.Copy(n, v * 3, vertices, v * 16 + 3, 3);
                if (uv.Length > 0) Array.Copy(uv, v * 2, vertices, v * 16 + 6, 2);
                if (strings) { Array.Copy(parameters, v * 4, vertices, v * 16 + 8, 4); Array.Copy(colors, v * 3, vertices, v * 16 + 12, 3); }
            }
            var indices = m.Indices is {} idx ? idx : Enumerable.Range(0, vertexCount).Select(x => (uint)x).ToArray();
            int start = m.Start, count = m.DrawCount;
            if (start < 0 || count < 0 || start > indices.Length - count || count % 3 != 0 || indices.Any(i => i >= vertexCount))
                throw new InvalidDataException($"Invalid triangle range: {name}");
            indices = indices.AsSpan(start, count).ToArray();
            int instanceCount = m.Count;
            var transforms = Attribute(m, "instanceMatrix", 16, 1, true); var world = Matrix(m.Matrix);
            if (instanceCount <= 0 || (transforms.Length != 0 ? transforms.Length != instanceCount * 16 : instanceCount != 1))
                throw new InvalidDataException($"Invalid instance count: {name}");
            var instances = new List<float>();
            for (int i = 0; i < instanceCount; i++)
            {
                var model = transforms.Length == 0 ? world : Matrix(transforms.AsSpan(i * 16, 16)) * world;
                if (!Matrix4x4.Invert(model, out var inverse)) throw new InvalidDataException($"Singular transform: {name}");
                AddMatrix(instances, model); var normal = Matrix4x4.Transpose(inverse);
                instances.AddRange([normal.M11, normal.M12, normal.M13, 0, normal.M21, normal.M22, normal.M23, 0, normal.M31, normal.M32, normal.M33, 0]);
            }
            var uniforms = m.Uniforms;
            float F(string key, float fallback = 0) => uniforms.TryGetValue(key, out var value) ? value.GetSingle() : fallback;
            var color = Floats(uniforms["diffuse"]); bool glass = m.Transmission;
            if (color.Length != 3 || color.Any(x => !float.IsFinite(x) || x < 0)) throw new InvalidDataException($"Invalid base color: {name}");
            bool wood = uniforms.TryGetValue("map", out var map);
            if (wood && map.GetProperty("texture").GetInt32() != 4) throw new InvalidDataException($"Unsupported material map: {name}");
            if (wood && uniforms.TryGetValue("mapTransform", out var mt))
            {
                var transform = Floats(mt);
                if (transform.Length != 9 || transform.Any(x => !float.IsFinite(x))) throw new InvalidDataException($"Invalid UV transform: {name}");
                for (int v = 0; v < vertexCount; v++) { float u = vertices[v * 16 + 6], vv = vertices[v * 16 + 7]; vertices[v * 16 + 6] = transform[0] * u + transform[3] * vv + transform[6]; vertices[v * 16 + 7] = transform[1] * u + transform[4] * vv + transform[7]; }
            }
            float[] material = [color[0],color[1],color[2],F("roughness",.5f),F("metalness"),F("clearcoat"),F("clearcoatRoughness",.1f),glass?1:0,
                F("nativeEnvironmentWeight",1),strings?1:0,wood?1:0,F("ior",1.5f),0,0,0,0];
            if (material.Any(x => !float.IsFinite(x)) || material[3] < 0 || material[3] > 1 || material[4] < 0 || material[4] > 1 || material[5] < 0 || material[5] > 1 || material[6] < 0 || material[6] > 1 || material[8] < 0 || material[11] <= 0)
                throw new InvalidDataException($"Invalid material domain: {name}");
            if (vertices.Any(x => !float.IsFinite(x)) || instances.Any(x => !float.IsFinite(x))) throw new InvalidDataException($"Nonfinite transformed asset: {name}");
            result.Meshes.Add(new(name, vertices, indices, instances.ToArray(), material, glass, strings, instanceCount, m.Id));
        }
        if (result.Meshes.Count != 17 || result.Meshes.Where(m => m.Name.Contains("keys")).Sum(m => m.InstanceCount) != 88 || result.Meshes.Count(m => m.Strings) != 1)
            throw new InvalidDataException("The selected collection topology changed; review the import selection.");
        return result;
    }
}
internal static class FiniteSpan
{
    public static bool ContainsAnyExceptFinite(this ReadOnlySpan<float> values) { foreach (float v in values) if (!float.IsFinite(v)) return true; return false; }
}
