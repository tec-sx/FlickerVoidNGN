using Straylight.Tests;

namespace Straylight.Engine.Managers.Threads.Tests;

public sealed class BackgroundJobTests : IDisposable
{
    private readonly ThreadManagerTestsBuilder _builder = new ThreadManagerTestsBuilder();

    [Fact]
    public void RunsOffTheMainThreadWhileTheCallerGoesOn()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        GatedJob job = new GatedJob();

        threads.Start(job);

        job.IsDone.Should().BeFalse();
        job.Gate.Set();
        job.Wait();
        job.IsDone.Should().BeTrue();
        job.Runs.Should().Be(1);
        job.Failure.Should().BeNull();
    }

    [Fact]
    public void WithNoWorkersItIsDoneWhenStartReturns()
    {
        ThreadManager threads = _builder.WithWorkers(0).Build();
        GatedJob job = new GatedJob();
        job.Gate.Set();

        threads.Start(job);

        job.IsDone.Should().BeTrue();
        job.Thread.Should().Be(Environment.CurrentManagedThreadId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void KeepsAFailureForWhoeverStartedItAndTheThreadsGoOn(int workers)
    {
        ThreadManager threads = _builder.WithWorkers(workers).Build();
        GatedJob failing = new GatedJob();
        failing.Fails = true;
        failing.Gate.Set();
        GatedJob next = new GatedJob();
        next.Gate.Set();

        threads.Start(failing);
        threads.Start(next);
        failing.Wait();
        next.Wait();

        failing.Failure.Should().BeOfType<InvalidOperationException>();
        next.Failure.Should().BeNull();
    }

    [Fact]
    public void OneThatHasNotBegunIsDoneByTheThreadThatWaitsForIt()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        GatedJob[] holding = new GatedJob[threads.BackgroundCount];
        for (int i = 0; i < holding.Length; i++)
        {
            holding[i] = new GatedJob();
            threads.Start(holding[i]);
            holding[i].Begun.Wait(TestContext.Current.CancellationToken);
        }

        GatedJob waiting = new GatedJob();
        waiting.Gate.Set();
        threads.Start(waiting);

        waiting.Wait();

        waiting.Thread.Should().Be(Environment.CurrentManagedThreadId);
        foreach (GatedJob job in holding)
        {
            job.Gate.Set();
            job.Wait();
        }

        waiting.Runs.Should().Be(1, "the place it still had in the queue runs nothing");
    }

    [Fact]
    public void AForIsNotHeldUpByJobsThatTakeTheirTime()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        GatedJob[] holding = new GatedJob[threads.BackgroundCount];
        for (int i = 0; i < holding.Length; i++)
        {
            holding[i] = new GatedJob();
            threads.Start(holding[i]);
            holding[i].Begun.Wait(TestContext.Current.CancellationToken);
        }

        CountingJob ranges = new CountingJob(100);
        threads.For(ref ranges, 100, 1);

        ranges.Counts.Should().AllSatisfy(count => count.Should().Be(1));
        foreach (GatedJob job in holding)
        {
            job.IsDone.Should().BeFalse();
            job.Gate.Set();
        }
    }

    [Fact]
    public void IsStartedAgainOnceDoneAndRefusedWhileItRuns()
    {
        ThreadManager threads = _builder.WithWorkers(1).Build();
        GatedJob job = new GatedJob();
        threads.Start(job);
        Action again = () => threads.Start(job);

        again.Should().Throw<InvalidOperationException>();
        job.Gate.Set();
        job.Wait();
        threads.Start(job);
        job.Wait();

        job.Runs.Should().Be(2);
    }

    [Fact]
    public void ADisposedManagerFinishesWhatRunsAndLeavesTheRest()
    {
        ThreadManager threads = _builder.WithWorkers(1).Build();
        GatedJob running = new GatedJob();
        GatedJob queued = new GatedJob();
        threads.Start(running);
        running.Begun.Wait(TestContext.Current.CancellationToken);
        threads.Start(queued);
        running.WaitBeforeEnd = 50;
        running.Gate.Set();

        threads.Dispose();

        running.IsDone.Should().BeTrue();
        queued.Runs.Should().Be(0);
    }

    [Fact]
    public void StartingAndFinishingOneAllocatesNothing()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        GatedJob job = new GatedJob();
        job.Gate.Set();
        for (int run = 0; run < 100; run++)
        {
            threads.Start(job);
            job.Wait();
        }

        long least = long.MaxValue;
        for (int round = 0; round < 5; round++)
        {
            job.Allocated = 0;
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int run = 0; run < 100; run++)
            {
                threads.Start(job);
                job.Wait();
            }

            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            least = Math.Min(least, made + job.Allocated);
        }

        least.Should().Be(0);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
