using System.Runtime.ExceptionServices;

namespace FlickerVoid.EngineLegacy.Runtime.Jobs;

/// <summary>
/// The engine's worker threads: dedicated background threads that sleep between calls and take ranges of a job from one counter,
/// the calling thread with them. Nothing is allocated per call; a job is an object its system keeps and runs every frame.
/// </summary>
public sealed class Jobs : IJobs, IDisposable
{
    private readonly Thread[] _threads;
    private readonly SemaphoreSlim _start = new(0);
    private readonly ManualResetEventSlim _finished = new(false);
    private readonly Lock _calling = new();
    private IRangeJob? _job;
    private int _count;
    private int _batch;
    private int _batches;
    private int _next;
    private int _active;
    private bool _stopping;
    private ExceptionDispatchInfo? _failure;

    [ThreadStatic]
    private static bool t_insideJob;

    /// <summary>Starts <paramref name="workers"/> threads; with none, every job runs on the caller.</summary>
    public Jobs(int workers)
    {
        _threads = new Thread[Math.Max(0, workers)];
        for (int index = 0; index < _threads.Length; index++)
        {
            Thread thread = new(Work) { IsBackground = true, Name = $"Jobs {index + 1}" };
            _threads[index] = thread;
            thread.Start();
        }
    }

    /// <summary>Runs every job on the calling thread: what tests use, and what threaded runs must match.</summary>
    public static IJobs Inline { get; } = new Jobs(0);

    public int WorkerCount => _threads.Length;

    /// <summary>The workers to start on a machine with <paramref name="cores"/> cores: all but two, kept for the main and audio threads, and at least one.</summary>
    public static int DefaultWorkerCount(int cores) => Math.Max(1, cores - 2);

    public void For(IRangeJob job, int count, int batch)
    {
        if (count <= 0)
        {
            return;
        }

        batch = Math.Max(1, batch);
        int batches = (count + batch - 1) / batch;
        if (_threads.Length == 0 || batches == 1 || t_insideJob || !_calling.TryEnter())
        {
            RunInline(job, count, batch);
            return;
        }

        try
        {
            RunShared(job, count, batch, batches);
        }
        finally
        {
            _calling.Exit();
        }
    }

    public void Dispose()
    {
        _stopping = true;
        if (_threads.Length > 0)
        {
            _start.Release(_threads.Length);
        }

        foreach (Thread thread in _threads)
        {
            thread.Join();
        }

        _start.Dispose();
        _finished.Dispose();
    }

    private static void RunInline(IRangeJob job, int count, int batch)
    {
        bool outer = !t_insideJob;
        t_insideJob = true;
        try
        {
            for (int start = 0; start < count; start += batch)
            {
                job.Execute(start, Math.Min(count, start + batch));
            }
        }
        finally
        {
            if (outer)
            {
                t_insideJob = false;
            }
        }
    }

    // Workers released for this call all check out before it returns, so none is left to take a range of the next call.
    private void RunShared(IRangeJob job, int count, int batch, int batches)
    {
        int helpers = Math.Min(_threads.Length, batches - 1);
        _job = job;
        _count = count;
        _batch = batch;
        _batches = batches;
        _failure = null;
        _finished.Reset();
        Volatile.Write(ref _active, helpers);
        Volatile.Write(ref _next, 0);
        _start.Release(helpers);

        t_insideJob = true;
        try
        {
            TakeRanges();
        }
        finally
        {
            t_insideJob = false;
        }

        _finished.Wait();
        _job = null;
        _failure?.Throw();
    }

    private void Work()
    {
        t_insideJob = true;
        while (true)
        {
            _start.Wait();
            if (_stopping)
            {
                return;
            }

            TakeRanges();
            if (Interlocked.Decrement(ref _active) == 0)
            {
                _finished.Set();
            }
        }
    }

    private void TakeRanges()
    {
        IRangeJob job = _job!;
        while (true)
        {
            int index = Interlocked.Increment(ref _next) - 1;
            if (index >= _batches)
            {
                return;
            }

            int start = index * _batch;
            int end = Math.Min(_count, start + _batch);
            try
            {
                job.Execute(start, end);
            }
            catch (Exception exception)
            {
                Interlocked.CompareExchange(ref _failure, ExceptionDispatchInfo.Capture(exception), null);
            }
        }
    }
}
