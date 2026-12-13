using System.Diagnostics;

namespace Straylight.Engine.Managers.Sound.Tests;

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
            .Contain("Sound plays through SDL's dummy driver, 4096 frames at a time.");
    }

    [Fact]
    public void LeavesRenderToTheDevice()
    {
        SoundManager sound = _builder.WithDummyDevice(512).Build();

        Action render = () => _builder.Render(256);

        render.Should().Throw<InvalidOperationException>();
    }
}
