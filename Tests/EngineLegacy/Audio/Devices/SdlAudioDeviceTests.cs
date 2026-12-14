using System.Diagnostics;

using FlickerVoid.EngineLegacy.Audio.Devices;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Tests.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Devices;

public sealed class SdlAudioDeviceTests
{
    [Fact]
    public void PullsTheMixerFromSdlsAudioThread()
    {
        Mixer mixer = new();
        SoundClip clip = MixerTestsBuilder.Constant(480);
        SoundClipSource source = new(clip);
        MixerCommand play = MixerCommand.Play(1, source, AudioBusType.Effects, 1, 1);
        mixer.Send(in play);

        // SDL's dummy driver plays to nowhere at the real pace, so this runs where there are no speakers.
        using SdlAudioDevice? device = SdlAudioDevice.TryOpen(mixer, out string problem, "dummy");
        Assert.SkipWhen(device is null, $"SDL opened no audio device: {problem}");
        Stopwatch waited = Stopwatch.StartNew();
        bool finished = false;
        while (!finished && waited.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(10);
            finished = mixer.TryTakeFinished(out _);
        }

        finished.Should().BeTrue();
        mixer.Position.Should().BeGreaterThanOrEqualTo(480);
        AudioTimingReport timing = device!.TakeTiming();
        timing.Callbacks.Should().BeGreaterThan(0, "the device times every call of its audio thread");
        timing.LongestRender.Should().BePositive();
    }

    [Fact]
    public void OpensWithTheBufferAskedFor()
    {
        Mixer mixer = new();

        using SdlAudioDevice? device = SdlAudioDevice.TryOpen(mixer, out string problem, "dummy", 4096);
        Assert.SkipWhen(device is null, $"SDL opened no audio device: {problem}");

        device!.BufferFrames.Should().Be(4096);
    }
}
