using System.IO.Compression;
using System.Text.Json;

namespace Arsenal.Piano.Core;

/// <summary>
/// Single-thread-owned CPU scene, independent of any graphics API or script VM.
/// Asset owns static geometry and baked textures. Frame is a delta: only its
/// changed attributes and texture commands should be uploaded/applied once.
/// Meshes retains the current attribute arrays for another renderer to consume.
/// Consumers must not mutate these shared arrays or retain them across an update.
/// </summary>
public sealed class SceneState
{
    public static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    readonly Dictionary<int, SceneMesh> meshes;
    public SceneFrame Asset { get; }
    public SceneFrame Frame { get; private set; }
    public IReadOnlyDictionary<int, SceneMesh> Meshes => meshes;
    public long Revision { get; private set; }

    public SceneState(SceneFrame asset)
    {
        Asset = Frame = asset;
        meshes = [];
        foreach (var mesh in asset.Meshes)
        {
            if (mesh.Id < 0 || !meshes.TryAdd(mesh.Id, new(mesh)))
                throw new InvalidDataException("Duplicate or negative scene mesh ID.");
            ValidateTransform(mesh);
        }
        if (asset.Textures.Select(t => t.Id).Distinct().Count() != asset.Textures.Count)
            throw new InvalidDataException("Duplicate scene texture ID.");
        foreach(var texture in asset.Textures)ValidateTexture(texture);
    }

    public static SceneState ReadCompressed(Stream stream)
    {
        using var zip = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        return new(JsonSerializer.Deserialize<SceneFrame>(zip, JsonOptions) ?? throw new InvalidDataException("Empty instrument asset."));
    }

    public void Apply(SceneFrame delta)
    {
        // Validate the entire update before publishing anything. IDs are identity,
        // not list offsets; backend resources survive frame ordering changes.
        if (delta.Meshes.Count != meshes.Count) throw new InvalidDataException("Instrument changed drawable topology without a rebuild.");
        var seen = new HashSet<int>();
        foreach (var update in delta.Meshes)
        {
            if (!seen.Add(update.Id) || !meshes.TryGetValue(update.Id, out var mesh))
                throw new InvalidDataException("Duplicate or unknown mesh ID in scene frame.");
            ValidateTransform(update);
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in update.Attributes)
            {
                if (!names.Add(a.Name) || !mesh.Attributes.TryGetValue(a.Name, out var original) ||
                    a.Size != original.Size || a.Divisor != original.Divisor || a.Data.Length != original.Data.Length)
                    throw new InvalidDataException($"Attribute topology changed without a rebuild: {mesh.Definition.Name}/{a.Name}");
                if(a.Data.Any(x=>!float.IsFinite(x)))throw new InvalidDataException($"Nonfinite attribute: {mesh.Definition.Name}/{a.Name}");
            }
            int available = mesh.Definition.Indices?.Length ?? mesh.Definition.Vertices;
            if (update.Count < 0 || update.Count > mesh.InstanceCapacity || update.Start < 0 ||
                update.DrawCount < 0 || update.Start > available - update.DrawCount)
                throw new InvalidDataException($"Invalid draw range: {mesh.Definition.Name}");
        }
        if (delta.Textures.Select(t => t.Id).Distinct().Count() != delta.Textures.Count)
            throw new InvalidDataException("Duplicate texture update.");
        foreach(var texture in delta.Textures)ValidateTexture(texture);
        foreach (var update in delta.Meshes)
        {
            var mesh = meshes[update.Id];
            update.Name = mesh.Definition.Name;
            mesh.Publish(update);
        }
        Frame = delta;
        Revision++;
    }

    static void ValidateTransform(NativeMeshData mesh)
    {
        if (mesh.Matrix.Length != 16 || mesh.Matrix.Any(x => !float.IsFinite(x)))
            throw new InvalidDataException($"Invalid transform: mesh {mesh.Id}");
    }

    static void ValidateTexture(TextureData texture)
    {
        if(texture.Id<0||texture.Width<=0||texture.Height<=0||texture.Channels is <1 or >4||
            !float.IsFinite(texture.Anisotropy)||texture.Anisotropy<0)
            throw new InvalidDataException($"Invalid texture layout: {texture.Id}");
        if(texture.Data is {} data && ((long)texture.Width*texture.Height*texture.Channels!=data.Length||data.Any(x=>!float.IsFinite(x))))
            throw new InvalidDataException($"Invalid texture data: {texture.Id}");
        if(texture.Commands.ValueKind is not (JsonValueKind.Undefined or JsonValueKind.Null or JsonValueKind.Array))
            throw new InvalidDataException($"Invalid canvas commands: {texture.Id}");
    }
}

public sealed class SceneMesh
{
    readonly Dictionary<string, AttributeData> attributes;
    public NativeMeshData Definition { get; }
    public NativeMeshData State { get; private set; }
    public IReadOnlyDictionary<string, AttributeData> Attributes => attributes;
    public int InstanceCapacity { get; }
    internal SceneMesh(NativeMeshData definition)
    {
        Definition = State = definition;
        attributes = definition.Attributes.ToDictionary(a => a.Name, StringComparer.Ordinal);
        if (attributes.Values.Any(a => a.Size <= 0 || a.Divisor is not (0 or 1) || a.Data.Length % a.Size != 0 || a.Data.Any(x=>!float.IsFinite(x))))
            throw new InvalidDataException($"Invalid attribute layout: {definition.Name}");
        InstanceCapacity = attributes.Values.Where(a => a.Divisor == 1)
            .Select(a => a.Data.Length / a.Size).DefaultIfEmpty(1).Min();
    }
    internal void Publish(NativeMeshData update)
    {
        foreach (var attribute in update.Attributes) attributes[attribute.Name] = attribute;
        State = update;
    }
}
