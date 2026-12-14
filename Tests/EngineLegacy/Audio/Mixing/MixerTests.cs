using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Mixing.Effects;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Mixing;

public sealed class MixerTests
{
    private readonly MixerTestsBuilder _builder = new();

    [Fact]
    public void PlaysAVoiceAtItsGainToEachEar()
    {
        SoundClip clip = MixerTestsBuilder.Constant(1000, 0.5f);
        _builder.Play(clip, left: 1, right: 0.5f);

        float[] heard = _builder.Device.Render(4);

        heard.Should().Equal(0.5f, 0.25f, 0.5f, 0.25f, 0.5f, 0.25f, 0.5f, 0.25f);
    }

    [Fact]
    public void CountsTheFramesItRendered()
    {
        _builder.Device.Render(300);
        _builder.Device.Render(212);

        _builder.Mixer.Position.Should().Be(512);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(256)]
    [InlineData(1000)]
    public void StartsAScheduledVoiceOnItsExactFrame(int start)
    {
        SoundClip clip = MixerTestsBuilder.Constant(5000);
        _builder.Play(clip, startFrame: start);

        float[] heard = _builder.Device.Render(start + 10);

        heard[(start - 1) * 2].Should().Be(0);
        heard[start * 2].Should().Be(1);
        heard.Take(start * 2).Should().OnlyContain(sample => sample == 0);
    }

    [Fact]
    public void KeepsTwoVoicesScheduledOnOneFrameInStep()
    {
        SoundClip ramp = MixerTestsBuilder.Ramp(900);
        _builder.Play(ramp, left: 1, right: 0, startFrame: 700);
        _builder.Device.Render(100);
        _builder.Play(ramp, left: 0, right: 1, startFrame: 700);

        float[] heard = _builder.Device.Render(1000);

        for (int frame = 0; frame < 1000; frame++)
        {
            heard[frame * 2].Should().Be(heard[(frame * 2) + 1]);
        }
    }

    [Fact]
    public void ReportsAVoiceFinishedWhenItsSourceRunsOut()
    {
        SoundClip clip = MixerTestsBuilder.Constant(100);
        int voice = _builder.Play(clip);

        float[] heard = _builder.Device.Render(300);

        heard[99 * 2].Should().Be(1);
        heard[100 * 2].Should().Be(0);
        _builder.TakeFinished().Should().Equal(voice);
    }

    [Fact]
    public void FadesAStoppedVoiceOutAndEndsIt()
    {
        SoundClip clip = MixerTestsBuilder.Constant(10000);
        int voice = _builder.Play(clip);
        _builder.Device.Render(256);
        MixerCommand stop = MixerCommand.Stop(voice, 100);
        _builder.Mixer.Send(in stop);

        float[] heard = _builder.Device.Render(256);

        heard[0].Should().Be(1);
        heard[50 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[100 * 2].Should().Be(0);
        _builder.TakeFinished().Should().Equal(voice);
    }

    [Fact]
    public void ScalesABusByItsGainAndEverythingByTheMasters()
    {
        SoundClip clip = MixerTestsBuilder.Constant(10000, 0.5f);
        _builder.Play(clip, AudioBusType.Music);
        _builder.Play(clip, AudioBusType.Effects);
        MixerCommand music = MixerCommand.SetBus(AudioBusType.Music, 0.5f);
        MixerCommand master = MixerCommand.SetBus(AudioBusType.Master, 0.5f);
        _builder.Mixer.Send(in music);
        _builder.Mixer.Send(in master);

        float[] heard = _builder.Device.Render(512);

        heard[^1].Should().BeApproximately(0.375f, 0.0001f);
    }

    [Fact]
    public void RampsAGainChangeAcrossABlockSoItNeverClicks()
    {
        SoundClip clip = MixerTestsBuilder.Constant(10000);
        int voice = _builder.Play(clip);
        _builder.Device.Render(256);
        MixerCommand quiet = MixerCommand.SetVoice(voice, 0, 0);
        _builder.Mixer.Send(in quiet);

        float[] heard = _builder.Device.Render(256);

        float largestStep = 0;
        for (int frame = 1; frame < 256; frame++)
        {
            float step = MathF.Abs(heard[frame * 2] - heard[(frame - 1) * 2]);
            largestStep = MathF.Max(largestStep, step);
        }

        largestStep.Should().BeLessThan(0.01f);
        heard[^1].Should().BeApproximately(0, 0.0001f);
    }

    [Fact]
    public void HoldsAPausedBussVoicesWhereTheyAre()
    {
        SoundClip ramp = MixerTestsBuilder.Ramp(900);
        _builder.Play(ramp);
        _builder.Device.Render(256);
        MixerCommand pause = MixerCommand.PauseBus(AudioBusType.Effects, true);
        _builder.Mixer.Send(in pause);

        float[] paused = _builder.Device.Render(256);
        MixerCommand resume = MixerCommand.PauseBus(AudioBusType.Effects, false);
        _builder.Mixer.Send(in resume);
        float[] resumed = _builder.Device.Render(4);

        paused.Should().OnlyContain(sample => sample == 0);
        resumed[0].Should().BeApproximately(0.256f, 0.0001f);
    }

    [Fact]
    public void DullsAVoiceBelowItsCutoff()
    {
        SoundClip shrill = MixerTestsBuilder.Alternating(10000);
        _builder.Play(shrill, cutoff: 500);

        float[] heard = _builder.Device.Render(512);

        heard.Skip(512).Max().Should().BeLessThan(0.1f);
    }

    [Fact]
    public void DullsABusBelowItsCutoff()
    {
        SoundClip shrill = MixerTestsBuilder.Alternating(100000);
        _builder.Play(shrill, AudioBusType.Ambience);
        MixerCommand dull = MixerCommand.SetBus(AudioBusType.Ambience, 1, 500);
        _builder.Mixer.Send(in dull);

        float[] heard = _builder.Device.Render(48000);

        heard.Skip(90000).Max().Should().BeLessThan(0.1f);
    }

    [Fact]
    public void DropsAVoiceWhenNoneIsFreeAndSaysSo()
    {
        SoundClip clip = MixerTestsBuilder.Constant(10000, 0.001f);
        for (int index = 0; index < Mixer.MaxVoices; index++)
        {
            _builder.Play(clip);
        }

        int dropped = _builder.Play(clip);
        _builder.Device.Render(16);

        _builder.TakeFinished().Should().Equal(dropped);
    }

    [Fact]
    public void TurnsALoudMixDownInsteadOfClippingIt()
    {
        SoundClip tone = MixerTestsBuilder.Sine(4800, 100, 0.8f);
        _builder.Play(tone);
        _builder.Play(tone);

        float[] heard = _builder.Device.Render(4800);

        heard.Should().OnlyContain(sample => MathF.Abs(sample) <= Limiter.FullScale);
        float[] lastCycle = heard[^960..];
        float loudest = lastCycle.Max(MathF.Abs);
        loudest.Should().BeGreaterThan(0.9f, "the limiter holds the mix just under full scale");
        List<double> gains = [];
        for (int frame = 4320; frame < 4800; frame++)
        {
            double mixed = 1.6 * Math.Sin(2 * Math.PI * 100 * frame / AudioFormat.SampleRate);
            if (Math.Abs(mixed) > 0.2)
            {
                gains.Add(heard[frame * 2] / mixed);
            }
        }

        double spread = gains.Max() - gains.Min();
        spread.Should().BeLessThan(0.05, "the tone is turned down whole, where clipping would flatten its peaks");
        _builder.Mixer.TakeLimit().Should().BeApproximately(Limiter.FullScale / 1.6f, 0.01f);
    }

    [Fact]
    public void LeavesAMixUnderFullScaleUntouched()
    {
        SoundClip clip = MixerTestsBuilder.Constant(1000, 0.5f);
        _builder.Play(clip);
        _builder.Play(clip, left: 0.5f, right: 0.5f);

        float[] heard = _builder.Device.Render(512);

        heard.Should().OnlyContain(sample => sample == 0.75f);
        _builder.Mixer.TakeLimit().Should().Be(1);
    }

    [Fact]
    public void RaisesTheMixByTheLimitersInputAndHoldsItUnderTheCeilingItIsGiven()
    {
        SoundClip clip = MixerTestsBuilder.Constant(96000, 0.25f);
        _builder.Play(clip);
        MixerCommand set = MixerCommand.SetLimiter(2, 1);
        _builder.Mixer.Send(in set);

        _builder.Device.Render(512);
        float[] raised = _builder.Device.Render(512);
        MixerCommand lower = MixerCommand.SetLimiter(4, 0.5f);
        _builder.Mixer.Send(in lower);
        _builder.Device.Render(512);
        float[] held = _builder.Device.Render(512);

        raised[^2].Should().BeApproximately(0.5f, 0.0001f, "the input gain comes before the limiter");
        held.Should().OnlyContain(sample => sample <= 0.5f + 0.0001f);
        held[^2].Should().BeApproximately(0.5f, 0.0001f);
    }

    [Fact]
    public void RampsTheLimitersInputAcrossABlockSoItNeverClicks()
    {
        SoundClip clip = MixerTestsBuilder.Constant(96000, 0.25f);
        _builder.Play(clip);
        _builder.Device.Render(512);
        MixerCommand set = MixerCommand.SetLimiter(2, 1);
        _builder.Mixer.Send(in set);

        float[] heard = _builder.Device.Render(512);

        heard[0].Should().BeLessThan(0.26f);
        heard[^2].Should().BeApproximately(0.5f, 0.0001f);
        for (int index = 2; index < heard.Length; index += 2)
        {
            float step = heard[index] - heard[index - 2];
            step.Should().BeLessThan(0.01f);
        }
    }

    [Fact]
    public void BringsTheGainBackAfterALoudPassage()
    {
        SoundClip loud = MixerTestsBuilder.Constant(480);
        SoundClip quiet = MixerTestsBuilder.Constant(96000, 0.5f);
        _builder.Play(loud);
        _builder.Play(loud);
        _builder.Play(quiet, startFrame: 480);

        _builder.Device.Render(480);
        _builder.Mixer.TakeLimit().Should().BeLessThan(0.6f);
        float[] later = _builder.Device.Render(TimeSpan.FromSeconds(1.5));

        later[^2].Should().Be(0.5f, "the release has brought the gain back to unity");
    }

    [Fact]
    public void StopsAVoiceOnAScheduledFrame()
    {
        SoundClip clip = MixerTestsBuilder.Constant(5000);
        int voice = _builder.Play(clip);
        MixerCommand stop = MixerCommand.StopAt(voice, 700, 0);
        _builder.Mixer.Send(in stop);

        float[] heard = _builder.Device.Render(710);

        heard[699 * 2].Should().Be(1);
        heard[700 * 2].Should().Be(0);
    }

    [Fact]
    public void FadesAVoiceOutFromAScheduledFrame()
    {
        SoundClip clip = MixerTestsBuilder.Constant(5000);
        int voice = _builder.Play(clip);
        MixerCommand stop = MixerCommand.StopAt(voice, 300, 100);
        _builder.Mixer.Send(in stop);

        float[] heard = _builder.Device.Render(410);

        heard[299 * 2].Should().Be(1);
        heard[350 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[405 * 2].Should().Be(0);
    }

    [Fact]
    public void NeverSoundsAVoiceStoppedOnTheFrameItStarts()
    {
        SoundClip clip = MixerTestsBuilder.Constant(5000);
        int voice = _builder.Play(clip, startFrame: 400);
        MixerCommand stop = MixerCommand.StopAt(voice, 400, 0);
        _builder.Mixer.Send(in stop);

        float[] heard = _builder.Device.Render(600);

        heard.Should().OnlyContain(sample => sample == 0);
        _builder.Mixer.TryTakeFinished(out int finished).Should().BeTrue();
        finished.Should().Be(voice);
    }

    [Fact]
    public void FadesAVoiceInFromItsStart()
    {
        SoundClip clip = MixerTestsBuilder.Constant(5000);
        SoundClipSource source = new(clip);
        MixerCommand play = MixerCommand.PlayOnGrid(1, source, AudioBusType.Music, 1, 100, 200);
        _builder.Mixer.Send(in play);

        float[] heard = _builder.Device.Render(400);

        heard[100 * 2].Should().Be(0);
        heard[200 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[350 * 2].Should().Be(1);
    }

    [Fact]
    public void StartsALateVoiceWhereItWouldHaveBeen()
    {
        SoundClip ramp = MixerTestsBuilder.Ramp(5000);
        _builder.Device.Render(1000);
        SoundClipSource source = new(ramp);
        MixerCommand play = MixerCommand.PlayOnGrid(1, source, AudioBusType.Music, 1, 400);
        _builder.Mixer.Send(in play);

        float[] heard = _builder.Device.Render(4);

        heard[0].Should().BeApproximately(0.6f, 0.0001f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(255)]
    public void HearsASteadyVoiceSampleForSampleAtItsGains(int start)
    {
        SoundClip clip = MixerTestsBuilder.Sine(2000, 440, 0.5f);
        _builder.Play(clip, left: 0.7f, right: 0.3f, startFrame: start);

        float[] heard = _builder.Device.Render(1500);

        for (int frame = start; frame < 1500; frame++)
        {
            float sample = clip.Samples[frame - start];
            heard[frame * 2].Should().Be(sample * 0.7f);
            heard[(frame * 2) + 1].Should().Be(sample * 0.3f);
        }
    }

    [Fact]
    public void ReportsTheLoudestSampleOfASteadyVoiceAndItsBus()
    {
        SoundClip clip = MixerTestsBuilder.Constant(1000, 0.25f);
        clip.Samples[301] = -0.9f;
        int voice = _builder.Play(clip, left: 0.5f, right: 0.25f);

        _builder.Device.Render(512);

        _builder.Mixer.TakeVoicePeak(voice).Should().Be(0.9f * 0.5f);
        _builder.Mixer.TakeBusPeak(AudioBusType.Effects).Should().Be(0.9f * 0.5f);
    }
}
