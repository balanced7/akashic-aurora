namespace Arsenal.Piano.Core;

/// <summary>Maps a wrapping millisecond driver clock onto the host monotonic clock.</summary>
public static class MidiTimestampClock
{
    // Pick the wrap nearest delivery. Assumes delivery lag < half the 49.7-day
    // counter period. This cannot calibrate an inaccurate/misbehaving driver clock.
    public static double FromMilliseconds(uint elapsed, double startedAt, double deliveredAt)
    {
        const double wrap = 4294967.296;
        double seconds = elapsed / 1000.0;
        double wraps = Math.Max(0, Math.Round(((deliveredAt - startedAt) - seconds) / wrap));
        return startedAt + seconds + wraps * wrap;
    }
}
