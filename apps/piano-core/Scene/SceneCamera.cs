using System.Numerics;

namespace Arsenal.Piano.Core;

public enum ClipDepth { NegativeOneToOne, ZeroToOne }

/// <summary>
/// Right-handed, Y-up scene camera. Matrices multiply row vectors (v * M).
/// Projection depth is explicit: the existing THREE simulation requires [-1,1],
/// while D3D uses [0,1]. Conversion preserves asymmetric lenses and jitter.
/// </summary>
public readonly record struct SceneCamera(Matrix4x4 View, Matrix4x4 Projection,
    ClipDepth Depth, int Width, int Height)
{
    public Matrix4x4 ProjectionFor(ClipDepth target)
    {
        if (!Enum.IsDefined(Depth) || !Enum.IsDefined(target)) throw new ArgumentOutOfRangeException(nameof(target));
        if (target == Depth) return Projection;
        var remap = Matrix4x4.Identity;
        remap.M33 = target == ClipDepth.ZeroToOne ? .5f : 2;
        remap.M43 = target == ClipDepth.ZeroToOne ? .5f : -1;
        return Projection * remap;
    }

    public void Validate()
    {
        if (Width <= 0 || Height <= 0 || !Enum.IsDefined(Depth)) throw new ArgumentOutOfRangeException(nameof(Width));
        if (Values(View).Any(x => !float.IsFinite(x)) || Values(Projection).Any(x => !float.IsFinite(x)))
            throw new ArgumentException("Camera matrices must be finite.");
    }

    public static float[] Values(Matrix4x4 m) => [m.M11,m.M12,m.M13,m.M14,m.M21,m.M22,m.M23,m.M24,
        m.M31,m.M32,m.M33,m.M34,m.M41,m.M42,m.M43,m.M44];
}
