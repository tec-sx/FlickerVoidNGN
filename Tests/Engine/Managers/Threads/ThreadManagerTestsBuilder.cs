using Straylight.Engine.Managers.Threads;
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

/// <summary>Notes whether it ran on the manager's main thread.</summary>
internal struct MainThreadJob : IRangeJob
{
    public ThreadManager Threads;
    public int MainThreadId;

    /// <summary>The ranges run, and those on which the manager was wrong about whether it runs on the main thread.</summary>
    public int[] Counts;

    public void Execute(int start, int end)
    {
        bool onMain = Environment.CurrentManagedThreadId == MainThreadId;
        Interlocked.Increment(ref Counts[0]);
        if (Threads.IsMainThread != onMain)
        {
            Interlocked.Increment(ref Counts[1]);
        }
    }
}
