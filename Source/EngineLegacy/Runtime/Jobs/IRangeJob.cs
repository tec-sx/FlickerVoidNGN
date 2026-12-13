namespace FlickerVoid.EngineLegacy.Runtime.Jobs;

/// <summary>Work split into ranges of indices that may run on any thread at once: each range writes only what its own indices own.</summary>
public interface IRangeJob
{
    /// <summary>Runs the indices from <paramref name="start"/> up to, not including, <paramref name="end"/>.</summary>
    void Execute(int start, int end);
}
