using System.Runtime.ExceptionServices;
using System.Text;

namespace Arsenal.Engine.Lifetime;

/// <summary>Attempt every release without losing the original failure.</summary>
public static class Cleanup
{
    public static void Run(params Action[] actions)
    {
        List<Exception> errors = [];
        foreach (var action in actions) try { action(); } catch (Exception error) { errors.Add(error); }
        if (errors.Count == 1) ExceptionDispatchInfo.Capture(errors[0]).Throw();
        if (errors.Count > 1) throw new AggregateException("Multiple cleanup operations failed.", errors);
    }

    public static void DisposeReverse(IEnumerable<IDisposable> resources) =>
        Run(resources.Reverse().Select(resource => (Action)resource.Dispose).ToArray());

    public static void Preserve(Exception primary, Action cleanup)
    {
        try { cleanup(); }
        catch (Exception secondary) {
            primary.Data["Cleanup failure"] = primary.Data["Cleanup failure"] is Exception earlier
                ? new AggregateException("Rollback failures.", earlier, secondary) : secondary;
        }
    }

    public static string Describe(Exception error)
    {
        var text = new StringBuilder(error.ToString());
        var seen = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        void Details(Exception current)
        {
            if (!seen.Add(current)) return;
            if (current.Data["Resource retirement pending"] is true)
                text.AppendLine().AppendLine("Resource retirement was still pending at this failure; ownership was retained.");
            if (current.Data["Cleanup failure"] is Exception cleanup) {
                text.AppendLine().AppendLine("Additional cleanup failure:").AppendLine(cleanup.ToString());
                Details(cleanup);
            }
            if (current is AggregateException aggregate) foreach (var child in aggregate.InnerExceptions) Details(child);
            else if (current.InnerException is Exception nested) Details(nested);
        }
        Details(error);
        return text.ToString();
    }
}
