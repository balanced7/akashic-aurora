namespace Arsenal.Engine.Animation;

public static class Easing
{
    /// <summary>Clamped quintic transition, with zero first/second derivatives at either end.</summary>
    public static float SmootherStep(float progress)
    {
        if (!float.IsFinite(progress)) throw new ArgumentOutOfRangeException(nameof(progress));
        float t = Math.Clamp(progress, 0, 1);
        return Math.Clamp(t * t * t * (10 + t * (-15 + 6 * t)), 0, 1);
    }
}
