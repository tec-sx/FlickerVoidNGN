using System;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Threads;

/// <summary>
/// The engine's worker threads: they sleep between calls and take ranges of a job from one counter, the calling thread with them.
/// A job is a struct, so the compiler makes one copy of the loop for each kind of job with the job's own code inside it, and running
/// one allocates nothing. Work that lasts over frames is a <see cref="BackgroundJob"/> on threads of its own. Nothing else in the
/// engine starts a thread but the sound device.
/// </summary>
public sealed unsafe class ThreadManager : IDisposable
{
    public readonly int WorkerCount;

    private readonly LogCategory _log;
    private readonly Thread[] _threads;
    private readonly SemaphoreSlim _start;
    private readonly SemaphoreSlim _finished;
    private readonly MainThread _mainThread;
    private readonly BackgroundThreads _background;

    // The call being shared: 1 while one runs, so a call made inside a job, or from a second thread, runs on its own thread.
    private int _busy;
    private delegate*<void*, int, int, void> _run;
    private void* _job;
    private int _count;
    private int _batch;
    private int _batches;
    private int _next;
    private int _active;
    private volatile bool _stopping;
    private ExceptionDispatchInfo? _failure;

    /// <summary>Starts the workers; with none, every job runs on the caller, as tests want.</summary>
    public ThreadManager(int workers, LogCategory log)
    {
        _log = log;
        WorkerCount = Math.Max(0, workers);
        _mainThread = MainThread.Here();
        _start = new SemaphoreSlim(0);
        // A semaphore, as a reset event makes its lock object on the first wait that blocks, in the middle of play.
        _finished = new SemaphoreSlim(0);
        _threads = new Thread[WorkerCount];
        for (int index = 0; index < _threads.Length; index++)
        {
            Thread thread = new Thread(Work);
            thread.IsBackground = true;
            thread.Name = "Worker " + (index + 1);
            _threads[index] = thread;
            thread.Start();
        }

        _background = new BackgroundThreads((WorkerCount + 1) / 2);
        if (_log.IsOn(LogLevel.Information))
        {
            Span<char> buffer = stackalloc char[96];
            LogText text = new LogText(buffer);
            text.Append(WorkerCount);
            text.Append(" worker threads and ");
            text.Append(_background.Count);
            text.Append(" for background jobs.");
            _log.Write(LogLevel.Information, text.AsSpan());
        }
    }

    /// <summary>True on the thread that made the manager, the main thread.</summary>
    public bool IsMainThread
    {
        get
        {
            return _mainThread.IsCurrent;
        }
    }

    /// <summary>The threads background jobs run on: one for every two workers, none when there are no workers.</summary>
    public int BackgroundCount
    {
        get
        {
            return _background.Count;
        }
    }

    /// <summary>The workers for a machine with <paramref name="cores"/> cores: all but two, kept for the main and sound threads, and at least one.</summary>
    public static int DefaultWorkerCount(int cores)
    {
        return Math.Max(1, cores - 2);
    }

    /// <summary>
    /// Splits 0 to <paramref name="count"/> into ranges of <paramref name="batch"/> and returns when all are done, with the job as
    /// the ranges left it. A failure in a range is thrown here once every range has run. The hand-off costs about 14 µs with three
    /// workers, so it pays off only above about 6 µs of work in all; below that, loop on the caller.
    /// </summary>
    public void For<T>(ref T job, int count, int batch)
        where T : struct, IRangeJob
    {
        if (count <= 0)
        {
            return;
        }

        if (batch < 1)
        {
            batch = 1;
        }

        int batches = (count + batch - 1) / batch;
        if (_threads.Length == 0 || batches == 1 || Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
        {
            RunInline(ref job, count, batch);
            return;
        }

        // The workers read the job through a pointer, so it is copied to this frame's stack, which nothing moves until the call returns.
        T shared = job;
        try
        {
            RunShared(&RunRange<T>, Unsafe.AsPointer(ref shared), count, batch, batches);
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }

        job = shared;
    }

    /// <summary>
    /// Has the job run on a background thread, after those started before it; it is done when <see cref="BackgroundJob.IsDone"/> says
    /// so. With no workers it runs here and now. A job already started and not done is refused.
    /// </summary>
    public void Start(BackgroundJob job)
    {
        _background.Start(job);
    }

    public void Dispose()
    {
        if (_stopping)
        {
            return;
        }

        _stopping = true;
        _background.Stop();
        if (_threads.Length > 0)
        {
            _start.Release(_threads.Length);
        }

        for (int index = 0; index < _threads.Length; index++)
        {
            _threads[index].Join();
        }

        _start.Dispose();
        _finished.Dispose();
    }

    private static void RunInline<T>(ref T job, int count, int batch)
        where T : struct, IRangeJob
    {
        for (int start = 0; start < count; start += batch)
        {
            int end = Math.Min(count, start + batch);
            job.Execute(start, end);
        }
    }

    private static void RunRange<T>(void* job, int start, int end)
        where T : struct, IRangeJob
    {
        ref T typed = ref Unsafe.AsRef<T>(job);
        typed.Execute(start, end);
    }

    // Workers released for this call all check out before it returns, so none is left to take a range of the next call.
    private void RunShared(delegate*<void*, int, int, void> run, void* job, int count, int batch, int batches)
    {
        int helpers = Math.Min(_threads.Length, batches - 1);
        _run = run;
        _job = job;
        _count = count;
        _batch = batch;
        _batches = batches;
        _failure = null;
        Volatile.Write(ref _active, helpers);
        Volatile.Write(ref _next, 0);
        _start.Release(helpers);

        TakeRanges();
        _finished.Wait();
        _job = null;
        ExceptionDispatchInfo? failure = _failure;
        if (failure is not null)
        {
            _failure = null;
            failure.Throw();
        }
    }

    private void Work()
    {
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
                _finished.Release();
            }
        }
    }

    private void TakeRanges()
    {
        delegate*<void*, int, int, void> run = _run;
        void* job = _job;
        int batch = _batch;
        int count = _count;
        int batches = _batches;
        while (true)
        {
            int index = Interlocked.Increment(ref _next) - 1;
            if (index >= batches)
            {
                return;
            }

            int start = index * batch;
            int end = Math.Min(count, start + batch);
            try
            {
                run(job, start, end);
            }
            catch (Exception exception)
            {
                ExceptionDispatchInfo captured = ExceptionDispatchInfo.Capture(exception);
                ExceptionDispatchInfo? first = Interlocked.CompareExchange(ref _failure, captured, null);
                if (first is not null)
                {
                    // Only the first failure is thrown on the caller; the others would vanish without this line.
                    _log.Write(LogLevel.Error, "A job failed in a call whose first failure is thrown; this is another one.", exception);
                }
            }
        }
    }
}
