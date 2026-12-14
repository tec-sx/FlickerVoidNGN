using FlickerVoid.EngineLegacy.Runtime.Jobs;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Jobs;

public sealed class JobsTests : IDisposable
{
    private readonly JobsTestsBuilder _builder = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    public void RunsEveryIndexExactlyOnce(int workers)
    {
        IJobs jobs = _builder.WithWorkers(workers).Build();
        CountingJob job = new(10_000);

        jobs.For(job, 10_000, 64);

        job.Counts.Should().AllSatisfy(count => count.Should().Be(1));
    }

    [Fact]
    public void ManyWorkersGiveTheSameResultsAsTheCallingThreadAlone()
    {
        IJobs threaded = _builder.WithWorkers(4).Build();
        SquaresJob alone = new(5_000);
        SquaresJob together = new(5_000);

        Runtime.Jobs.Jobs.Inline.For(alone, 5_000, 7);
        threaded.For(together, 5_000, 7);

        together.Results.Should().Equal(alone.Results);
    }

    [Fact]
    public void RunsAgainAndAgainWithoutLosingOrRepeatingARange()
    {
        IJobs jobs = _builder.WithWorkers(3).Build();
        CountingJob job = new(300);

        for (int run = 0; run < 500; run++)
        {
            jobs.For(job, 300, 1);
        }

        job.Counts.Should().AllSatisfy(count => count.Should().Be(500));
    }

    [Fact]
    public void AnEmptyRangeRunsNothing()
    {
        IJobs jobs = _builder.WithWorkers(2).Build();
        CountingJob job = new(1);

        jobs.For(job, 0, 16);

        job.Counts[0].Should().Be(0);
    }

    [Fact]
    public void AFailureInAJobIsThrownOnTheCallerAndTheJobsStillRun()
    {
        IJobs jobs = _builder.WithWorkers(2).Build();
        FailingJob failing = new(failAt: 37);
        CountingJob counting = new(100);

        Action run = () => jobs.For(failing, 100, 4);

        run.Should().Throw<InvalidOperationException>().WithMessage("*37*");
        jobs.For(counting, 100, 4);
        counting.Counts.Should().AllSatisfy(count => count.Should().Be(1));
    }

    [Fact]
    public void AJobThatRunsJobsRunsThemOnItsOwnThread()
    {
        IJobs jobs = _builder.WithWorkers(2).Build();
        NestingJob job = new(jobs, 40);

        jobs.For(job, 40, 1);

        job.Inner.Counts.Should().AllSatisfy(count => count.Should().Be(40));
    }

    [Fact]
    public void TheDefaultLeavesTwoCoresForTheMainAndAudioThreads()
    {
        int workers = Runtime.Jobs.Jobs.DefaultWorkerCount(16);

        workers.Should().Be(14);
        Runtime.Jobs.Jobs.DefaultWorkerCount(2).Should().Be(1);
    }

    public void Dispose() => _builder.Dispose();
}
