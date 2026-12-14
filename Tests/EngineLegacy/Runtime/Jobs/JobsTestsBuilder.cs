using FlickerVoid.EngineLegacy.Runtime.Jobs;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Jobs;

/// <summary>Builds job pools with a number of workers and disposes them after the test.</summary>
internal sealed class JobsTestsBuilder : IDisposable
{
    private readonly List<Runtime.Jobs.Jobs> _made = [];
    private int _workers;

    public JobsTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public IJobs Build()
    {
        Runtime.Jobs.Jobs jobs = new(_workers);
        _made.Add(jobs);
        return jobs;
    }

    public void Dispose()
    {
        foreach (Runtime.Jobs.Jobs jobs in _made)
        {
            jobs.Dispose();
        }
    }
}

/// <summary>Counts how many times each index ran.</summary>
internal sealed class CountingJob(int count) : IRangeJob
{
    public int[] Counts { get; } = new int[count];

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            Interlocked.Increment(ref Counts[index]);
        }
    }
}

/// <summary>Writes each index's square.</summary>
internal sealed class SquaresJob(int count) : IRangeJob
{
    public long[] Results { get; } = new long[count];

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            Results[index] = (long)index * index;
        }
    }
}

/// <summary>Throws when it reaches one index.</summary>
internal sealed class FailingJob(int failAt) : IRangeJob
{
    public void Execute(int start, int end)
    {
        if (failAt >= start && failAt < end)
        {
            throw new InvalidOperationException($"Failed at {failAt}.");
        }
    }
}

/// <summary>Runs another job from inside each of its ranges.</summary>
internal sealed class NestingJob(IJobs jobs, int count) : IRangeJob
{
    public CountingJob Inner { get; } = new(count);

    public void Execute(int start, int end)
    {
        for (int index = start; index < end; index++)
        {
            jobs.For(Inner, count, 8);
        }
    }
}
