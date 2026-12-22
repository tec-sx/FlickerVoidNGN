using System.Diagnostics;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Threads.Tests;

/// <summary>Builds the thread manager under test with the workers a test asks for, and takes it down after.</summary>
internal sealed class ThreadManagerTestsBuilder : IDisposable
{
    private readonly List<ThreadManager> _built = new List<ThreadManager>();
    private int _workers;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(16, 4096);

    public ThreadManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public ThreadManager Build()
    {
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log log = new Log(logOptions);
        ThreadManager threads = new ThreadManager(_workers, log.Category("Threads"));
        _built.Add(threads);
        return threads;
    }

    public void Dispose()
    {
        foreach (ThreadManager threads in _built)
        {
            threads.Dispose();
        }
    }
}

/// <summary>Counts how often each index ran.</summary>
internal struct CountingJob : IRangeJob
{
    public int[] Counts;

    public CountingJob(int count)
    {
        Counts = new int[count];
    }

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            Interlocked.Increment(ref Counts[index]);
        }
    }
}

/// <summary>Writes each index's square, so runs can be compared.</summary>
internal struct SquaresJob : IRangeJob
{
    public long[] Results;

    public SquaresJob(int count)
    {
        Results = new long[count];
    }

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            Results[index] = (long)index * index;
        }
    }
}

/// <summary>Throws at one index.</summary>
internal struct FailingJob : IRangeJob
{
    public int FailAt;

    public FailingJob(int failAt)
    {
        FailAt = failAt;
    }

    public void Execute(int start, int end)
    {
        if (FailAt >= start && FailAt < end)
        {
            throw new InvalidOperationException("Failed at " + FailAt + ".");
        }
    }
}

/// <summary>Throws in every range.</summary>
internal struct EveryRangeFailingJob : IRangeJob
{
    public void Execute(int start, int end)
    {
        throw new InvalidOperationException("Failed at " + start + ".");
    }
}

/// <summary>Runs a counting job from inside each of its own ranges.</summary>
internal struct NestingJob : IRangeJob
{
    public ThreadManager Threads;
    public CountingJob Inner;
    public int Count;

    public NestingJob(ThreadManager threads, int count)
    {
        Threads = threads;
        Inner = new CountingJob(count);
        Count = count;
    }

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            Threads.For(ref Inner, Count, 1);
        }
    }
}

/// <summary>Adds up the indices into a total kept in the job itself, to show the caller gets the job back.</summary>
internal struct SummingJob : IRangeJob
{
    public long Total;

    public void Execute(int start, int end)
    {
        long sum = 0;
        for (int index = start; index < end; index++)
        {
            sum += index;
        }

        Interlocked.Add(ref Total, sum);
    }
}

/// <summary>
/// Notes on each range whether the manager knew it ran on the main thread. The first range on the main thread waits for a worker's
/// first range and a worker's for the main thread's, so both take part however the system hands out its cores.
/// </summary>
internal struct MainThreadJob : IRangeJob
{
    private const int MainSide = 0;
    private const int WorkerSide = 1;
    private const int WaitSeconds = 10;

    public ThreadManager Threads;
    public int MainThreadId;

    /// <summary>The ranges run, those on which the manager was wrong about the main thread, and those the main thread ran.</summary>
    public int[] Counts;
    public int[] Started;

    public void Execute(int start, int end)
    {
        bool onMain = Environment.CurrentManagedThreadId == MainThreadId;
        int mine = WorkerSide;
        int other = MainSide;
        if (onMain)
        {
            mine = MainSide;
            other = WorkerSide;
        }

        Volatile.Write(ref Started[mine], 1);
        long giveUp = Stopwatch.GetTimestamp() + Stopwatch.Frequency * WaitSeconds;
        while (Volatile.Read(ref Started[other]) == 0 && Stopwatch.GetTimestamp() < giveUp)
        {
            Thread.Yield();
        }

        Interlocked.Increment(ref Counts[0]);
        if (Threads.IsMainThread != onMain)
        {
            Interlocked.Increment(ref Counts[1]);
        }

        if (onMain)
        {
            Interlocked.Increment(ref Counts[2]);
        }
    }
}

/// <summary>A background job that says when it has begun and ends when the test opens its gate.</summary>
internal sealed class GatedJob : BackgroundJob
{
    public readonly ManualResetEventSlim Begun = new ManualResetEventSlim();
    public readonly ManualResetEventSlim Gate = new ManualResetEventSlim();
    public bool Fails;
    public int WaitBeforeEnd;
    public int Runs;
    public int Thread;

    /// <summary>What the threads that ran it allocated from each of their runs to their next.</summary>
    public long Allocated;

    [ThreadStatic]
    private static long _allocatedBefore;

    protected override void Execute()
    {
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        if (Thread != 0)
        {
            Allocated += allocated - _allocatedBefore;
        }

        _allocatedBefore = allocated;
        Thread = Environment.CurrentManagedThreadId;
        Runs++;
        Begun.Set();
        Gate.Wait();
        if (WaitBeforeEnd > 0)
        {
            System.Threading.Thread.Sleep(WaitBeforeEnd);
        }

        if (Fails)
        {
            throw new InvalidOperationException("The job failed.");
        }
    }
}
