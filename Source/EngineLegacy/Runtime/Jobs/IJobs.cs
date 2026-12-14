namespace FlickerVoid.EngineLegacy.Runtime.Jobs;

/// <summary>Runs range jobs over the engine's worker threads.</summary>
public interface IJobs
{
    /// <summary>How many threads besides the caller's take ranges.</summary>
    int WorkerCount { get; }

    /// <summary>
    /// Runs <paramref name="job"/> over the indices 0 to <paramref name="count"/> in ranges of <paramref name="batch"/>, on the workers
    /// and the calling thread, and returns when every range is done; the first failure is thrown here. Called from inside a job, or
    /// while the workers are busy, it runs on the calling thread alone.
    /// </summary>
    void For(IRangeJob job, int count, int batch);
}
