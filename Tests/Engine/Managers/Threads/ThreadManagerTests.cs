using Straylight.Engine.Managers.Threads;

namespace Straylight.Engine.Managers.Threads.Tests;

public sealed class ThreadManagerTests : IDisposable
{
    private readonly ThreadManagerTestsBuilder _builder = new ThreadManagerTestsBuilder();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void RunsEveryIndexExactlyOnce(int workers)
    {
        ThreadManager threads = _builder.WithWorkers(workers).Build();
        CountingJob job = new CountingJob(10_000);

        threads.For(ref job, 10_000, 64);

        job.Counts.Should().AllSatisfy(count => count.Should().Be(1));
    }

    [Fact]
    public void ManyWorkersGiveTheSameResultsAsTheCallingThreadAlone()
    {
        ThreadManager alone = _builder.WithWorkers(0).Build();
        ThreadManager together = _builder.WithWorkers(4).Build();
        SquaresJob first = new SquaresJob(5_000);
        SquaresJob second = new SquaresJob(5_000);

        alone.For(ref first, 5_000, 7);
        together.For(ref second, 5_000, 7);

        second.Results.Should().Equal(first.Results);
    }

    [Fact]
    public void RunsAgainAndAgainWithoutLosingOrRepeatingARange()
    {
        ThreadManager threads = _builder.WithWorkers(3).Build();
        CountingJob job = new CountingJob(300);

        for (int run = 0; run < 500; run++)
        {
            threads.For(ref job, 300, 1);
        }

        job.Counts.Should().AllSatisfy(count => count.Should().Be(500));
    }

    [Fact]
    public void AnEmptyRangeRunsNothing()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        CountingJob job = new CountingJob(1);

        threads.For(ref job, 0, 16);

        job.Counts[0].Should().Be(0);
    }

    [Fact]
    public void LogsTheFailuresOfACallThatAreNotThrown()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        EveryRangeFailingJob failing = default;

        Action run = () => threads.For(ref failing, 8, 1);

        run.Should().Throw<InvalidOperationException>();
        int errors = 0;
        for (int index = 0; index < _builder.Output.Count; index++)
        {
            if (_builder.Output.GetLevel(index) == Microsoft.Extensions.Logging.LogLevel.Error)
            {
                errors++;
                _builder.Output.GetText(index).ToString().Should().StartWith("A job failed in a call whose first failure is thrown");
            }
        }

        errors.Should().Be(7, "eight ranges failed and one failure is thrown");
    }

    [Fact]
    public void AFailureInAJobIsThrownOnTheCallerAndTheJobsStillRun()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        FailingJob failing = new FailingJob(37);
        CountingJob counting = new CountingJob(100);

        Action run = () => threads.For(ref failing, 100, 4);

        run.Should().Throw<InvalidOperationException>().WithMessage("*37*");
        threads.For(ref counting, 100, 4);
        counting.Counts.Should().AllSatisfy(count => count.Should().Be(1));
    }

    [Fact]
    public void AJobThatRunsJobsRunsThemOnItsOwnThread()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        NestingJob job = new NestingJob(threads, 40);

        threads.For(ref job, 40, 1);

        job.Inner.Counts.Should().AllSatisfy(count => count.Should().Be(40));
    }

    [Fact]
    public void TheCallerGetsTheJobBackAsTheRangesLeftIt()
    {
        ThreadManager threads = _builder.WithWorkers(3).Build();
        SummingJob job = new SummingJob();

        threads.For(ref job, 1000, 10);

        job.Total.Should().Be(499_500);
    }

    [Fact]
    public void RunningAJobAllocatesNothingOnTheCaller()
    {
        ThreadManager threads = _builder.WithWorkers(3).Build();
        CountingJob job = new CountingJob(1000);
        threads.For(ref job, 1000, 10);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int run = 0; run < 100; run++)
        {
            threads.For(ref job, 1000, 10);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        allocated.Should().Be(0);
    }

    [Fact]
    public void KnowsTheThreadThatMadeIt()
    {
        ThreadManager threads = _builder.WithWorkers(2).Build();
        MainThreadJob job = new MainThreadJob();
        job.Threads = threads;
        job.MainThreadId = Environment.CurrentManagedThreadId;
        job.Counts = new int[3];
        job.Started = new int[2];
        bool onOther = true;

        Thread other = new Thread(() => onOther = threads.IsMainThread);
        other.Start();
        other.Join();
        threads.For(ref job, 64, 1);

        threads.IsMainThread.Should().BeTrue();
        onOther.Should().BeFalse();
        job.Counts[0].Should().Be(64);
        job.Counts[1].Should().Be(0, "each range knows whether it runs on the main thread, whichever thread took it");
        job.Counts[2].Should().BeInRange(1, 63, "the caller ran some of the ranges and the workers the rest");
    }

    [Fact]
    public void TheDefaultLeavesTwoCoresForTheMainAndSoundThreads()
    {
        int workers = ThreadManager.DefaultWorkerCount(16);

        workers.Should().Be(14);
        ThreadManager.DefaultWorkerCount(2).Should().Be(1);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
