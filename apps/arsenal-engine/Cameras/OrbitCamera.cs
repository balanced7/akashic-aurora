using System.Numerics;

namespace Arsenal.Engine.Cameras;

/// <summary>Y-up orbit mathematics; zero yaw/elevation places the eye along +Z from the target.</summary>
public static class OrbitCamera
{
    public static Vector3 DirectionToEye(float yawRadians, float elevationRadians)
    {
        if (!float.IsFinite(yawRadians)) throw new ArgumentOutOfRangeException(nameof(yawRadians));
        if (!float.IsFinite(elevationRadians)) throw new ArgumentOutOfRangeException(nameof(elevationRadians));
        float c = MathF.Cos(elevationRadians);
        return new Vector3(MathF.Sin(yawRadians) * c, MathF.Sin(elevationRadians), MathF.Cos(yawRadians) * c);
    }

    public static Vector3 Position(Vector3 target, float yawRadians, float elevationRadians, float distance)
    {
        if (!float.IsFinite(target.X) || !float.IsFinite(target.Y) || !float.IsFinite(target.Z))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (!float.IsFinite(distance) || distance <= 0) throw new ArgumentOutOfRangeException(nameof(distance));
        Vector3 eye = target + DirectionToEye(yawRadians, elevationRadians) * distance;
        if (!float.IsFinite(eye.X) || !float.IsFinite(eye.Y) || !float.IsFinite(eye.Z) || eye == target)
            throw new ArgumentOutOfRangeException(nameof(distance), "The eye position cannot be represented at this world origin. Rebase the scene or use a larger distance.");
        return eye;
    }
}
