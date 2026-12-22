using Microsoft.Extensions.Logging;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class ClipFillerTests : IDisposable
{
    private const int Step = 1000;

    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void MakesAClipsSamplesInTheBackgroundWhileItIsHeldAlready()
    {
        _builder.WithWorkers(1).Build();
        using GatedFiller filler = new GatedFiller();

        SoundClip clip = _builder.Sound.CreateClip(filler, 1, Step * 4);
        float before = clip.SamplesSoFar[0];
        bool readyBefore = clip.IsReady;
        filler.Open();
        bool ready = SpinWait.SpinUntil(() => clip.IsReady, TimeSpan.FromSeconds(20));

        clip.Frames.Should().Be(Step * 4);
        readyBefore.Should().BeFalse();
        before.Should().Be(0, "what is not made yet is silent");
        ready.Should().BeTrue();
        clip.SamplesSoFar.AsSpan().ToArray().Should().OnlyContain(sample => sample == 0.5f);
        filler.MainThreadSteps.Should().Be(0);
    }

    [Fact]
    public void HasWhereAVoiceStartsReadyAtOnceWhateverTheBackgroundIsBusyWith()
    {
        _builder.WithWorkers(1).Build();
        using GatedFiller busy = new GatedFiller();
        SteppedFiller filler = new SteppedFiller();
        _builder.Sound.CreateClip(busy, 1, Step * 4);
        SpinWait.SpinUntil(() => busy.Waits, TimeSpan.FromSeconds(20)).Should().BeTrue();

        SoundClip clip = _builder.Sound.CreateClip(filler, 1, Step * 100);
        int atOnce = filler.Steps;
        _builder.Play(clip);
        float[] heard = SoundManagerTestsBuilder.LeftOf(_builder.Render(2000));
        int played = filler.Steps;
        clip.PrepareFrom(Step * 50);
        int prepared = filler.Steps;
        busy.Open();

        atOnce.Should().Be(0);
        heard.Should().OnlyContain(sample => sample == 0.5f);
        played.Should().BeInRange(2, 10, "a voice waits for its first moments alone");
        prepared.Should().BeInRange(51, 60);
    }

    [Fact]
    public void GivesAllItsSamplesToWhoeverAsksForThem()
    {
        _builder.WithWorkers(1).Build();
        using GatedFiller busy = new GatedFiller();
        _builder.Sound.CreateClip(busy, 1, Step);
        SpinWait.SpinUntil(() => busy.Waits, TimeSpan.FromSeconds(20)).Should().BeTrue();

        SoundClip clip = _builder.Sound.CreateClip(new SteppedFiller(2), 2, Step * 3);
        float[] part = new float[8];
        int read = clip.Read(Step * 2, part);
        int beyond = clip.Read((Step * 3) - 1, part);
        float[] all = clip.Samples.AsSpan().ToArray();
        busy.Open();

        read.Should().Be(4);
        beyond.Should().Be(1, "one frame is left there");
        part.Should().OnlyContain(sample => sample == 0.5f);
        all.Should().HaveCount(Step * 6).And.OnlyContain(sample => sample == 0.5f);
    }

    [Fact]
    public void MakesTheClipsInTurns()
    {
        _builder.WithWorkers(1).Build();
        using GatedFiller busy = new GatedFiller();
        _builder.Sound.CreateClip(busy, 1, Step);
        SpinWait.SpinUntil(() => busy.Waits, TimeSpan.FromSeconds(20)).Should().BeTrue();
        List<int> order = new List<int>();
        SoundClip first = _builder.Sound.CreateClip(new OrderedFiller(order, 1), 1, Step * 3);
        SoundClip second = _builder.Sound.CreateClip(new OrderedFiller(order, 2), 1, Step * 3);

        busy.Open();
        SpinWait.SpinUntil(() => first.IsReady && second.IsReady, TimeSpan.FromSeconds(20)).Should().BeTrue();

        order.Should().HaveCount(6);
        order.Take(4).Should().BeEquivalentTo(new int[] { 1, 1, 2, 2 }, "a long clip does not keep the others silent");
    }

    [Fact]
    public void LeavesTheRestSilentAndTellsOnceWhenItFails()
    {
        _builder.Build();
        FailingFiller filler = new FailingFiller();

        SoundClip clip = _builder.Sound.CreateClip(filler, 1, Step * 3);

        float[] samples = clip.Samples.AsSpan().ToArray();
        samples[0].Should().Be(0.5f);
        samples[Step].Should().Be(0);
        clip.IsReady.Should().BeTrue();
        filler.IsDisposed.Should().BeTrue();
        _builder.GetMessages(LogLevel.Warning).Should().ContainSingle().Which.Should().Contain("out of notes");
    }

    [Fact]
    public void FreesAClipWhoseSamplesAreStillBeingMade()
    {
        _builder.WithWorkers(1).Build();
        using GatedFiller busy = new GatedFiller();
        _builder.Sound.CreateClip(busy, 1, Step);
        SpinWait.SpinUntil(() => busy.Waits, TimeSpan.FromSeconds(20)).Should().BeTrue();
        SteppedFiller filler = new SteppedFiller();
        SoundClip clip = _builder.Sound.CreateClip(filler, 1, Step * 3);

        clip.Dispose();
        busy.Open();

        filler.IsDisposed.Should().BeTrue();
        filler.Steps.Should().Be(0);
        clip.Read(0, new float[4]).Should().Be(0, "a freed clip has nothing to read");
        clip.Samples.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void StopsWithTheSoundManager()
    {
        _builder.WithWorkers(1).Build();
        SteppedFiller filler = new SteppedFiller();
        _builder.Sound.CreateClip(filler, 1, Step * 20_000);

        _builder.Sound.Dispose();

        filler.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void GoesOnAtTheNextUpdateWhereItsTimeRanOut()
    {
        _builder.Build();
        SlowFiller filler = new SlowFiller();

        SoundClip clip = _builder.Sound.CreateClip(filler, 1, Step * 10);
        bool readyAtOnce = clip.IsReady;
        for (int update = 0; update < 20 && !clip.IsReady; update++)
        {
            _builder.Sound.Update();
        }

        readyAtOnce.Should().BeFalse("the clips take turns with the other background jobs");
        clip.IsReady.Should().BeTrue();
    }

    [Fact]
    public void BringsAFileOfAnotherRateToTheMixersStepByStepAsItWouldAtOnce()
    {
        _builder.WithWorkers(1).Build();
        float[] tone = SoundManagerTestsBuilder.Tone(20_000, 700, 0.5f);

        SoundClip clip = _builder.Sound.CreateClip(tone, 1, 44100);

        clip.Frames.Should().Be(21769);
        float[] samples = clip.Samples.AsSpan().ToArray();
        for (int frame = 256; frame < samples.Length - 256; frame++)
        {
            double expected = 0.5 * Math.Sin(2 * Math.PI * 700 * frame * 44100 / (48000.0 * 48000.0));
            samples[frame].Should().BeApproximately((float)expected, 0.002f);
        }
    }

    /// <summary>Fills a step of halves at a time, counting them.</summary>
    private sealed class SteppedFiller : ClipFiller
    {
        private readonly int _channels;
        private int _steps;

        public SteppedFiller(int channels = 1)
        {
            _channels = channels;
        }

        public int Steps => Volatile.Read(ref _steps);

        public bool IsDisposed { get; private set; }

        public override int Fill(Span<float> samples, int ready)
        {
            samples.Slice(ready * _channels, Step * _channels).Fill(0.5f);
            Interlocked.Increment(ref _steps);
            return Step;
        }

        public override void Dispose()
        {
            IsDisposed = true;
        }
    }

    /// <summary>Waits before its first step until it is opened.</summary>
    private sealed class GatedFiller : ClipFiller
    {
        private readonly ManualResetEventSlim _gate = new ManualResetEventSlim(false);
        private readonly int _mainThread = Environment.CurrentManagedThreadId;
        private int _mainThreadSteps;
        private int _waits;

        public bool Waits => Volatile.Read(ref _waits) != 0;

        public int MainThreadSteps => Volatile.Read(ref _mainThreadSteps);

        public void Open()
        {
            _gate.Set();
        }

        public override int Fill(Span<float> samples, int ready)
        {
            Volatile.Write(ref _waits, 1);
            _gate.Wait(TimeSpan.FromSeconds(30));
            if (Environment.CurrentManagedThreadId == _mainThread)
            {
                Interlocked.Increment(ref _mainThreadSteps);
            }

            samples.Slice(ready, Step).Fill(0.5f);
            return Step;
        }

        public override void Dispose()
        {
            _gate.Set();
        }
    }

    /// <summary>Writes its number down at every step.</summary>
    private sealed class OrderedFiller : ClipFiller
    {
        private readonly List<int> _order;
        private readonly int _number;

        public OrderedFiller(List<int> order, int number)
        {
            _order = order;
            _number = number;
        }

        public override int Fill(Span<float> samples, int ready)
        {
            _order.Add(_number);
            return Step;
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>Fills one step and fails at the next.</summary>
    private sealed class FailingFiller : ClipFiller
    {
        public bool IsDisposed { get; private set; }

        public override int Fill(Span<float> samples, int ready)
        {
            if (ready > 0)
            {
                throw new InvalidDataException("out of notes");
            }

            samples.Slice(0, Step).Fill(0.5f);
            return Step;
        }

        public override void Dispose()
        {
            IsDisposed = true;
        }
    }

    /// <summary>Takes a while over each step.</summary>
    private sealed class SlowFiller : ClipFiller
    {
        public override int Fill(Span<float> samples, int ready)
        {
            Thread.Sleep(30);
            return Step;
        }

        public override void Dispose()
        {
        }
    }
}
