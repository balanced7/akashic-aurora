using System.Numerics;

namespace Arsenal.Engine.Cameras;

/// <summary>Vertical field of view in radians. Positive offset moves the image up in NDC.</summary>
public readonly record struct PerspectiveLens(float VerticalFovRadians, float AspectRatio, float VerticalOffsetNdc = 0);

/// <summary>Fits world-space points by moving the eye along a ray from a fixed target.</summary>
/// <remarks>
/// X/Y NDC range is [-1,1]. This does not construct a projection or choose a depth convention;
/// OpenGL and Direct3D backends supply their own matrices. Coordinates and distances share
/// the caller's world units. Fit every relevant bound corner, not just an object's center.
/// The caller chooses a far plane that contains the fitted points.
/// </remarks>
public static class PerspectiveFraming
{
    public static float RequiredDistance(ReadOnlySpan<Vector3> points, Vector3 target, Vector3 directionToEye,
        Vector3 worldUp, PerspectiveLens lens, float ndcMargin = .9f, float minimumDistance = .001f, float minimumDepth = .001f)
    {
        if (points.IsEmpty) throw new ArgumentException("At least one point is required.", nameof(points));
        if (!Finite(target)) throw new ArgumentOutOfRangeException(nameof(target));
        if (!Finite(directionToEye) || !float.IsFinite(directionToEye.LengthSquared()) || directionToEye.LengthSquared() < 1e-12f)
            throw new ArgumentOutOfRangeException(nameof(directionToEye));
        if (!Finite(worldUp) || !float.IsFinite(worldUp.LengthSquared()) || worldUp.LengthSquared() < 1e-12f)
            throw new ArgumentOutOfRangeException(nameof(worldUp));
        if (!float.IsFinite(ndcMargin) || ndcMargin <= 0 || ndcMargin > 1)
            throw new ArgumentOutOfRangeException(nameof(ndcMargin));
        if (!float.IsFinite(lens.VerticalFovRadians) || lens.VerticalFovRadians <= 0 || lens.VerticalFovRadians >= MathF.PI ||
            !float.IsFinite(lens.AspectRatio) || lens.AspectRatio <= 0 ||
            !float.IsFinite(lens.VerticalOffsetNdc) || Math.Abs(lens.VerticalOffsetNdc) >= ndcMargin)
            throw new ArgumentOutOfRangeException(nameof(lens));
        if (!float.IsFinite(minimumDistance) || minimumDistance <= 0) throw new ArgumentOutOfRangeException(nameof(minimumDistance));
        if (!float.IsFinite(minimumDepth) || minimumDepth <= 0) throw new ArgumentOutOfRangeException(nameof(minimumDepth));

        Vector3 forward = -Vector3.Normalize(directionToEye);
        Vector3 right = Vector3.Cross(forward, Vector3.Normalize(worldUp));
        if (right.LengthSquared() < 1e-12f)
            throw new ArgumentException("The up vector must not be parallel to the view ray.", nameof(worldUp));
        right = Vector3.Normalize(right);
        Vector3 up = Vector3.Cross(right, forward);
        float tan = MathF.Tan(lens.VerticalFovRadians * .5f);
        double distance = minimumDistance;
        foreach (Vector3 point in points)
        {
            if (!Finite(point)) throw new ArgumentException("All points must be finite.", nameof(points));
            Vector3 q = point - target;
            double x = Vector3.Dot(q, right), y = Vector3.Dot(q, up), depth = Vector3.Dot(q, forward);
            double verticalMargin = ndcMargin - (y >= 0 ? lens.VerticalOffsetNdc : -lens.VerticalOffsetNdc);
            double projectedDepth = Math.Max(Math.Abs(x) / ((double)tan * lens.AspectRatio * ndcMargin), Math.Abs(y) / (tan * verticalMargin));
            distance = Math.Max(distance, Math.Max(minimumDepth, projectedDepth) - depth);
        }
        // Round outward: a small near-depth clearance can disappear when added to a
        // large world-space distance. Returning the nearest float may put a point on the eye plane.
        float result = (float)distance;
        if (result < distance) result = MathF.BitIncrement(result);
        if (!float.IsFinite(result)) throw new ArgumentException("The framing calculation exceeds finite world coordinates.");
        return result;
    }

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
