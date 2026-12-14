using Arsenal.Engine.Lifetime;

namespace Arsenal.Piano.Core;

/// <summary>Identity is a backend fingerprint, not necessarily a unique hardware ID.</summary>
public sealed record MidiEndpoint(int Id, string Name, string Identity)
{
    public static MidiEndpoint? Unique(IEnumerable<MidiEndpoint> devices, string identity) =>
        Only(devices.Where(d => d.Id >= 0 && d.Identity == identity));

    public static MidiEndpoint? Saved(IEnumerable<MidiEndpoint> devices, string identity, string name) =>
        identity.Length > 0 ? Unique(devices, identity) : Only(devices.Where(d => d.Id >= 0 && d.Name == name));

    static MidiEndpoint? Only(IEnumerable<MidiEndpoint> matches)
    {
        var found = matches.Take(2).ToArray();
        return found.Length == 1 ? found[0] : null;
    }
}

public interface IMidiInputPort : IDisposable { void Start(); }
public interface IMidiInputDriver
{
    // Open transfers ownership before Start. On failed Open the driver owns rollback.
    // Receive timestamps use the same monotonic clock as MidiInputSession, measured
    // when the event was generated, so events buffered before resume can be rejected.
    IMidiInputPort Open(MidiEndpoint device, Action<int, double> receive);
}

public interface IMidiInputSession : IDisposable
{
    MidiQueue Queue { get; }
    int Generation { get; }
    bool Listening { get; }
    MidiEndpoint? Retained { get; }
    bool NeedsReconnect { get; }
    long Received { get; }
    long NoteOnsReceived { get; }
    void Connect(MidiEndpoint device);
    void Pause();
    void Release();
    void ObserveCatalog(IEnumerable<MidiEndpoint> devices);
}

/// <summary>
/// One owner thread controls lifetime; driver callbacks only read an immutable subscription.
/// Pause retains the physical port. Release and switching devices cross the driver boundary.
/// </summary>
public sealed class MidiInputSession(IMidiInputDriver driver, Func<double> clock) : IMidiInputSession
{
    sealed class Connection(MidiEndpoint endpoint)
    {
        public MidiEndpoint Endpoint = endpoint;
        public IMidiInputPort? Port;
        public bool NeedsReopen;
    }
    sealed record Subscription(Connection? Connection, int Generation, double Since, MidiQueue Queue);
    Subscription subscription = new(null, 0, 0, new());
    Connection? retained;
    bool disposed;
    long received, noteOns;

    public MidiQueue Queue => Volatile.Read(ref subscription).Queue;
    public int Generation => Volatile.Read(ref subscription).Generation;
    public bool Listening => Volatile.Read(ref subscription).Connection != null;
    public MidiEndpoint? Retained => retained?.Endpoint;
    public bool NeedsReconnect => retained?.NeedsReopen == true;
    public long Received => Interlocked.Read(ref received);
    public long NoteOnsReceived => Interlocked.Read(ref noteOns);

    public void Connect(MidiEndpoint device)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (device.Id < 0) { Pause(); return; }
        if (retained is { NeedsReopen: false } ready && ready.Endpoint == device) {
            if (!Listening) Subscribe(ready);
            return;
        }
        Release(); // Failure deliberately prevents opening a replacement.
        var connection = new Connection(device) { NeedsReopen = true };
        retained = connection;
        try {
            connection.Port = driver.Open(device, (data, time) => Receive(connection, data, time));
            connection.Port.Start();
            connection.NeedsReopen = false;
            Subscribe(connection);
        } catch (Exception error) {
            Cleanup.Preserve(error, Release);
            throw;
        }
    }

    void Subscribe(Connection connection) => Volatile.Write(ref subscription,
        new(connection, unchecked(Generation + 1), clock(), new()));

    public void Pause() => Volatile.Write(ref subscription,
        new(null, unchecked(Generation + 1), 0, new()));

    void Receive(Connection connection, int data, double time)
    {
        var current = Volatile.Read(ref subscription);
        // Conservatively discard the ambiguous millisecond at resume for coarse
        // driver clocks. Replaying an old note-on could otherwise leave a stuck key.
        if (!ReferenceEquals(current.Connection, connection) || !double.IsFinite(time) || time < current.Since) return;
        int status = data & 255;
        if (status is < 0x80 or >= 0xF0) return;
        Interlocked.Increment(ref received);
        if ((status & 240) == 0x90 && ((data >> 16) & 127) > 0) Interlocked.Increment(ref noteOns);
        // An old callback can finish after Pause. Its entire queue (including overflow)
        // belongs to the old subscription and is never consumed by the new one.
        current.Queue.Enqueue(new(data, time, current.Generation));
    }

    /// <summary>Call only when the catalog changes. Missing/ambiguous identity stays invalidated.</summary>
    public void ObserveCatalog(IEnumerable<MidiEndpoint> devices)
    {
        if (retained == null) return;
        var match = MidiEndpoint.Unique(devices, retained.Endpoint.Identity);
        if (match != null) { retained.Endpoint = match; return; }
        retained.NeedsReopen = true;
        Pause();
    }

    public void Release()
    {
        Pause();
        if (retained == null) return;
        retained.NeedsReopen = true;
        retained.Port?.Dispose(); // Keep ownership if a driver refuses close.
        retained = null;
    }

    public void Dispose() { disposed = true; Release(); }
}
