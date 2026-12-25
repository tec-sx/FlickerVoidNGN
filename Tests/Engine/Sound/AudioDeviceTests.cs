using System.Diagnostics;

namespace Straylight.Engine.Sound.Tests;

public sealed class AudioDeviceTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysThroughSdlsSoundThreadAndTellsOfTheEnd()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();
        SoundClip clip = _builder.Constant(480);
        VoiceHandle voice = _builder.Play(clip);

        Stopwatch waited = Stopwatch.StartNew();
        bool finished = false;
        while (!finished && waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(10);
            sound.Update();
            finished = sound.Finished.Length > 0;
        }

        SoundMeters meters = new SoundMeters();
        sound.TakeMeters(meters);

        finished.Should().BeTrue();
        sound.Finished[0].Should().Be(voice);
        sound.Position.Should().BeGreaterThanOrEqualTo(480);
        sound.HasDevice.Should().BeFalse("SDL's dummy driver plays to nowhere");
        meters.Timing.Callbacks.Should().BePositive("the device times every call of its sound thread");
        meters.Timing.LongestRender.Should().BePositive();
    }

    [Fact]
    public void OpensWithTheBufferAskedFor()
    {
        _builder.WithDummyDevice(4096).Build();

        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Information).Should()
            .Contain("Sound plays through the system's device on SDL's dummy driver, 4096 frames at a time.");
    }

    [Fact]
    public void ListsTheOutputDevicesByName()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();

        string[] devices = sound.GetDevices();

        devices.Should().NotBeEmpty();
        devices.Should().OnlyContain(name => name.Length > 0);
    }

    [Fact]
    public void ListsNoDevicesWithoutOne()
    {
        SoundManager sound = _builder.Build();

        sound.GetDevices().Should().BeEmpty();
    }

    [Fact]
    public void GoesOnPlayingThroughTheDeviceNamedLater()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();
        SoundClip clip = _builder.Constant(4800);
        VoiceHandle voice = _builder.Play(clip);
        string name = sound.GetDevices()[0];

        sound.Settings.Device.Set(name);
        List<VoiceHandle> finished = WaitForTheEnd(sound);

        finished.Should().Equal(voice);
        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Information).Should()
            .Contain("Sound plays through \"" + name + "\" on SDL's dummy driver, 512 frames at a time.");
        // A busy machine may also warn of sound asked for too late, which says nothing of the device.
        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Warning).Should().NotContain(line => line.Contains("could not be opened"));
    }

    [Fact]
    public void PlaysThroughTheSystemsDeviceWhenTheOneNamedIsNotThere()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();
        SoundClip clip = _builder.Constant(4800);
        VoiceHandle voice = _builder.Play(clip);

        sound.Settings.Device.Set("A headset left at home");
        List<VoiceHandle> finished = WaitForTheEnd(sound);

        finished.Should().Equal(voice);
        sound.IsPulled.Should().BeTrue();
        List<string> warnings = _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Warning);
        warnings.Should().ContainSingle(line => line.StartsWith("The sound device \"A headset left at home\" could not be opened, so the system's own plays: "));
    }

    [Fact]
    public void LeavesRenderToTheDevice()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();

        Action render = () => _builder.Render(256);

        render.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LogsAFailureOfTheMixerOnceWhileItLasts()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();
        VoiceDescription description = new VoiceDescription(AudioBusType.Music);
        sound.Play(new LyingSource(), in description);

        List<string> errors = WaitForMessages(sound, Microsoft.Extensions.Logging.LogLevel.Error);
        Thread.Sleep(100);
        sound.Update();

        errors.Should().NotBeEmpty("a mixer that throws leaves a trace");
        errors[0].Should().StartWith("The mixer failed while filling ").And.EndWith("played silent instead. Its first failure follows.");
        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Error).Should().HaveCount(1, "it is told once while every frame has one");
    }

    [Fact]
    public void WarnsOfAFrameInWhichTheDeviceAskedTooLate()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();
        VoiceDescription description = new VoiceDescription(AudioBusType.Music);
        sound.Play(new SlowSource(3, 80), in description);

        List<string> warnings = WaitForMessages(sound, Microsoft.Extensions.Logging.LogLevel.Warning);

        warnings.Should().Contain(line => line.StartsWith("The sound device asked for sound too late ", StringComparison.Ordinal));
    }

    /// <summary>Updates the manager until its log holds a line at the level, for five seconds at most.</summary>
    private static List<VoiceHandle> WaitForTheEnd(SoundManager sound)
    {
        List<VoiceHandle> finished = new List<VoiceHandle>();
        Stopwatch waited = Stopwatch.StartNew();
        while (finished.Count == 0 && waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(10);
            sound.Update();
            finished.AddRange(sound.Finished.ToArray());
        }

        return finished;
    }

    private List<string> WaitForMessages(SoundManager sound, Microsoft.Extensions.Logging.LogLevel level)
    {
        Stopwatch waited = Stopwatch.StartNew();
        List<string> lines = new List<string>();
        while (lines.Count == 0 && waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(10);
            sound.Update();
            lines = _builder.GetMessages(level);
        }

        return lines;
    }

    /// <summary>Says it filled twice the frames there was room for, which the mixer cannot take.</summary>
    private sealed class LyingSource : ISoundSource
    {
        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            return stereo.Length;
        }

        public long Skip(long frames)
        {
            return frames;
        }
    }

    /// <summary>Holds the sound thread for some milliseconds in each of its first reads, as a blocking collection would.</summary>
    private sealed class SlowSource : ISoundSource
    {
        private readonly int _milliseconds;
        private int _left;

        public SlowSource(int reads, int milliseconds)
        {
            _left = reads;
            _milliseconds = milliseconds;
        }

        public SoundClip? Clip => null;

        public int Read(Span<float> stereo)
        {
            if (_left > 0)
            {
                _left--;
                Thread.Sleep(_milliseconds);
            }

            stereo.Clear();
            return stereo.Length / 2;
        }

        public long Skip(long frames)
        {
            return frames;
        }
    }
}
