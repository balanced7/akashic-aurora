namespace Arsenal.Engine.Lifetime;

/// <summary>
/// Single-owner deferred release. A failed retirement keeps resources strongly
/// rooted even when a constructor fails or a local using statement unwinds.
/// Release retries are allowed; new submissions must stop after a failure.
/// </summary>
public sealed class RetirementScope(Action retire, Action validate)
{
    static readonly HashSet<RetirementScope> stalled = [];
    readonly Dictionary<object, Action> pending = new(ReferenceEqualityComparer.Instance);
    bool releasing;
    public bool Quiescing { get; private set; }
    public int PendingCount => pending.Count;

    public void Release(object owner, Action release)
    {
        // Owners may release their children. The outer retirement already covers
        // those children; do not query a device being torn down a second time.
        if (releasing) { release(); return; }
        try { retire(); }
        catch (Exception error) {
            Quiescing = true;
            pending[owner] = release;
            lock (stalled) stalled.Add(this);
            error.Data["Resource retirement pending"] = true;
            throw;
        }

        // Retire proved that every retained resource is safe to release. The
        // current owner goes last (it may own the device needed by the others).
        pending.Remove(owner);
        var releases = pending.Values.ToArray();
        pending.Clear();
        lock (stalled) stalled.Remove(this);
        releasing = true;
        try { Cleanup.Run([validate, .. releases, release]); }
        finally { releasing = false; }
    }
}
