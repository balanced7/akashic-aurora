using System.Numerics;

namespace Arsenal.Engine.Animation;

/// <summary>Analytic first-order response to a target held constant during a step.</summary>
public static class Damping
{
    /// <param name="timeConstant">Seconds to close approximately 63.2% of the gap.</param>
    /// <remarks>Does not clamp elapsed time. The caller owns pause/stall policy.</remarks>
    public static float Exponential(float from, float to, float deltaSeconds, float timeConstant)
    {
        Validate(deltaSeconds, timeConstant);
        if (!float.IsFinite(from) || !float.IsFinite(to))
            throw new ArgumentOutOfRangeException(nameof(from), "Animation endpoints must be finite.");
        if (deltaSeconds == 0) return from;
        return Blend(from, to, MathF.Exp(-deltaSeconds / timeConstant));
    }

    public static Vector3 Exponential(Vector3 from, Vector3 to, float deltaSeconds, float timeConstant)
    {
        Validate(deltaSeconds, timeConstant);
        if (!Finite(from) || !Finite(to))
            throw new ArgumentOutOfRangeException(nameof(from), "Animation endpoints must be finite.");
        if (deltaSeconds == 0) return from;
        float decay = MathF.Exp(-deltaSeconds / timeConstant);
        return new(Blend(from.X, to.X, decay), Blend(from.Y, to.Y, decay), Blend(from.Z, to.Z, decay));
    }

    // Finite opposite endpoints can overflow a float subtraction before multiplication.
    static float Blend(float from, float to, float decay) => (float)((double)to + ((double)from - to) * decay);

    static void Validate(float deltaSeconds, float timeConstant)
    {
        if (!float.IsFinite(deltaSeconds) || deltaSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        if (!float.IsFinite(timeConstant) || timeConstant <= 0)
            throw new ArgumentOutOfRangeException(nameof(timeConstant));
    }

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
