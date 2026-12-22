using Straylight.Engine.Managers.Sound.Mixing;
using Straylight.Tests;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class SoundManagerTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public SoundManagerTests()
    {
        _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void PlaysAVoiceAtItsGainToEachEar()
    {
        SoundClip clip = _builder.Constant(1000, 0.5f);
        _builder.Play(clip, left: 1, right: 0.5f);

        float[] heard = _builder.Render(4);

        heard.Should().Equal(0.5f, 0.25f, 0.5f, 0.25f, 0.5f, 0.25f, 0.5f, 0.25f);
    }

    [Fact]
    public void CountsTheFramesItHandedOut()
    {
        _builder.Render(300);
        _builder.Render(212);

        _builder.Sound.Position.Should().Be(512);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(256)]
    [InlineData(1000)]
    public void StartsAScheduledVoiceOnItsExactFrame(int start)
    {
        SoundClip clip = _builder.Constant(5000);
        _builder.Play(clip, startFrame: start);

        float[] heard = _builder.Render(start + 10);

        heard[(start - 1) * 2].Should().Be(0);
        heard[start * 2].Should().Be(1);
        for (int index = 0; index < start * 2; index++)
        {
            heard[index].Should().Be(0);
        }
    }

    [Fact]
    public void KeepsTwoVoicesScheduledOnOneFrameInStep()
    {
        SoundClip ramp = _builder.Ramp(900);
        _builder.Play(ramp, left: 1, right: 0, startFrame: 700);
        _builder.Render(256);
        _builder.Play(ramp, left: 0, right: 1, startFrame: 700);

        float[] heard = _builder.Render(1024);

        for (int frame = 0; frame < 1024; frame++)
        {
            heard[frame * 2].Should().Be(heard[(frame * 2) + 1]);
        }
    }

    [Fact]
    public void TellsOfAVoiceThatPlayedOutAtTheNextUpdate()
    {
        SoundClip clip = _builder.Constant(100);
        VoiceHandle voice = _builder.Play(clip);

        float[] heard = _builder.Render(300);
        bool playingBefore = _builder.Sound.IsPlaying(voice);
        List<VoiceHandle> finished = _builder.TakeFinished();

        heard[99 * 2].Should().Be(1);
        heard[100 * 2].Should().Be(0);
        playingBefore.Should().BeTrue("a voice plays until the Update that tells of its end");
        finished.Should().Equal(voice);
        _builder.Sound.IsPlaying(voice).Should().BeFalse();
        _builder.Sound.VoicesPlaying.Should().Be(0);
    }

    [Fact]
    public void FadesAStoppedVoiceOutAndEndsIt()
    {
        SoundClip clip = _builder.Constant(10000);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Render(256);
        _builder.Sound.Stop(voice, 100f / AudioFormat.SampleRate);

        float[] heard = _builder.Render(256);

        heard[0].Should().Be(1);
        heard[50 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[100 * 2].Should().Be(0);
        _builder.TakeFinished().Should().Equal(voice);
    }

    [Fact]
    public void ScalesABusByItsGainAndEverythingByTheMasters()
    {
        SoundClip clip = _builder.Constant(10000, 0.5f);
        _builder.Play(clip, AudioBusType.Music);
        _builder.Play(clip, AudioBusType.Effects);
        _builder.Sound.SetBus(AudioBusType.Music, 0.5f);
        _builder.Sound.SetBus(AudioBusType.Master, 0.5f);

        float[] heard = _builder.Render(512);

        heard[heard.Length - 1].Should().BeApproximately(0.375f, 0.0001f);
    }

    [Fact]
    public void FollowsTheVolumesOfTheAudioVariables()
    {
        SoundClip clip = _builder.Constant(10000, 0.5f);
        _builder.Play(clip, AudioBusType.Music);
        _builder.Play(clip, AudioBusType.Dialogue);
        _builder.Sound.SetBus(AudioBusType.Music, 0.5f);
        _builder.Configuration.Execute("audio.Music 0.5");
        _builder.Configuration.Execute("audio.Dialogue 0");

        float[] heard = _builder.Render(512);

        heard[heard.Length - 1].Should().BeApproximately(0.125f, 0.0001f, "the volume scales the gain the bus was given");
    }

    [Fact]
    public void MutedItIsSilentAndUnmutedAsLoudAsBefore()
    {
        SoundClip clip = _builder.Constant(10000, 0.5f);
        _builder.Play(clip);
        _builder.Configuration.Execute("audio.Master 0.5");

        _builder.Sound.IsMuted = true;
        float[] muted = _builder.Render(512);
        _builder.Sound.IsMuted = false;
        float[] back = _builder.Render(512);

        muted[muted.Length - 1].Should().Be(0);
        back[back.Length - 1].Should().BeApproximately(0.25f, 0.0001f);
        _builder.Sound.Settings.Master.Number.Should().Be(0.5f, "the player's volume is not touched");
    }

    [Fact]
    public void RampsAGainChangeAcrossABlockSoItNeverClicks()
    {
        SoundClip clip = _builder.Constant(10000);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Render(256);
        _builder.Sound.SetVoice(voice, 0, 0);

        float[] heard = _builder.Render(256);

        float largestStep = 0;
        for (int frame = 1; frame < 256; frame++)
        {
            float step = MathF.Abs(heard[frame * 2] - heard[(frame - 1) * 2]);
            largestStep = MathF.Max(largestStep, step);
        }

        largestStep.Should().BeLessThan(0.01f);
        heard[heard.Length - 1].Should().BeApproximately(0, 0.0001f);
    }

    [Fact]
    public void HoldsAPausedBussVoicesWhereTheyAre()
    {
        SoundClip ramp = _builder.Ramp(2000);
        _builder.Play(ramp);
        _builder.Render(256);
        _builder.Sound.PauseBus(AudioBusType.Effects, true);

        _builder.Render(256);
        float[] paused = _builder.Render(1024);
        _builder.Sound.PauseBus(AudioBusType.Effects, false);
        _builder.Render(256);
        float[] resumed = _builder.Render(4);

        paused.Should().OnlyContain(sample => sample == 0);
        resumed[0].Should().BeApproximately(0.768f, 0.0001f, "the block that faded out and the block that faded in are all that played meanwhile");
    }

    [Fact]
    public void FadesABusOverABlockAsItIsPausedAndAsItGoesOn()
    {
        SoundClip held = _builder.Constant(5000, 0.5f);
        _builder.Play(held);
        _builder.Render(256);
        _builder.Sound.PauseBus(AudioBusType.Effects, true);

        float[] falling = SoundManagerTestsBuilder.LeftOf(_builder.Render(256));
        _builder.Render(512);
        _builder.Sound.PauseBus(AudioBusType.Effects, false);
        float[] rising = SoundManagerTestsBuilder.LeftOf(_builder.Render(256));
        float[] after = SoundManagerTestsBuilder.LeftOf(_builder.Render(4));

        float step = 0.5f / 256;
        LargestStep(falling, 0.5f).Should().BeLessThan(step * 1.5f, "a bus cut in one sample clicks");
        falling[falling.Length - 1].Should().BeApproximately(0, step * 1.5f);
        LargestStep(rising, 0).Should().BeLessThan(step * 1.5f);
        rising[rising.Length - 1].Should().BeApproximately(0.5f, step * 1.5f);
        after[0].Should().Be(0.5f);
    }

    [Fact]
    public void AStopSetAheadWaitsOutAPause()
    {
        SoundClip clip = _builder.Constant(20000);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Sound.StopAt(voice, 2048, 0);
        _builder.Render(512);
        _builder.Sound.PauseBus(AudioBusType.Effects, true);
        _builder.Render(256);

        _builder.Render(4096);
        _builder.Sound.PauseBus(AudioBusType.Effects, false);
        _builder.Render(256);
        float[] heard = _builder.Render(1280);

        heard[1023 * 2].Should().Be(1, "of its 2,048 frames the voice had played 768 before the pause and 256 as it went on");
        heard[1024 * 2].Should().Be(0);
    }

    [Fact]
    public void AStartSetAheadWaitsOutAPause()
    {
        SoundClip clip = _builder.Constant(20000);
        _builder.Play(clip, startFrame: 1024);
        _builder.Render(256);
        _builder.Sound.PauseBus(AudioBusType.Effects, true);
        _builder.Render(256);

        _builder.Render(4096);
        _builder.Sound.PauseBus(AudioBusType.Effects, false);
        float[] heard = _builder.Render(1024);

        heard[(512 * 2) - 2].Should().Be(0, "512 frames were left until its start when the bus was held");
        heard[512 * 2].Should().Be(1);
    }

    [Fact]
    public void AVoiceThatHadStartedIsNotMadeToWaitAgainByAPause()
    {
        SoundClip ramp = _builder.Ramp(20000);
        _builder.Play(ramp, startFrame: 100);
        _builder.Render(512);
        _builder.Sound.PauseBus(AudioBusType.Effects, true);
        _builder.Render(256);

        _builder.Render(4096);
        _builder.Sound.PauseBus(AudioBusType.Effects, false);
        _builder.Render(256);
        float[] heard = _builder.Render(4);

        heard[0].Should().BeApproximately(0.924f, 0.0001f, "it goes on from where it was: 412 frames before the pause, 512 through the two fades");
    }

    [Fact]
    public void DullsAVoiceBelowItsCutoff()
    {
        SoundClip shrill = _builder.Alternating(10000);
        _builder.Play(shrill, cutoff: 500);

        float[] heard = _builder.Render(512);

        float loudest = 0;
        for (int index = 512; index < heard.Length; index++)
        {
            loudest = MathF.Max(loudest, heard[index]);
        }

        loudest.Should().BeLessThan(0.1f);
    }

    [Fact]
    public void DullsABusBelowItsCutoff()
    {
        SoundClip shrill = _builder.Alternating(100000);
        _builder.Play(shrill, AudioBusType.Ambience);
        _builder.Sound.SetBus(AudioBusType.Ambience, 1, 500);

        float[] heard = _builder.Render(48000);

        float loudest = 0;
        for (int index = 90000; index < heard.Length; index++)
        {
            loudest = MathF.Max(loudest, heard[index]);
        }

        loudest.Should().BeLessThan(0.1f);
    }

    [Fact]
    public void RefusesAVoiceWhenAllAreTakenAndSaysSoOnce()
    {
        SoundClip clip = _builder.Constant(10000, 0.001f);
        for (int index = 0; index < SoundManager.MaxVoices; index++)
        {
            _builder.Play(clip);
        }

        VoiceHandle refused = _builder.Play(clip);
        _builder.Sound.Update();
        _builder.Play(clip);
        _builder.Sound.Update();

        refused.IsNone.Should().BeTrue();
        _builder.Sound.IsPlaying(refused).Should().BeFalse();
        _builder.GetMessages(Microsoft.Extensions.Logging.LogLevel.Warning).Should().ContainSingle()
            .Which.Should().Contain("all 64 voices were taken");
    }

    [Fact]
    public void GivesAnEndedVoicesSlotToTheNextAndForgetsTheOldHandle()
    {
        SoundClip clip = _builder.Constant(10);
        VoiceHandle first = _builder.Play(clip);
        _builder.Render(256);
        _builder.TakeFinished();

        VoiceHandle second = _builder.Play(clip);
        _builder.Sound.Stop(first, 0);
        float[] heard = _builder.Render(4);

        second.Slot.Should().Be(first.Slot);
        second.Should().NotBe(first);
        _builder.Sound.IsPlaying(first).Should().BeFalse();
        heard[0].Should().Be(1, "stopping the old handle leaves the slot's new voice playing");
    }

    [Fact]
    public void TurnsALoudMixDownInsteadOfClippingIt()
    {
        SoundClip tone = _builder.Sine(4800, 100, 0.8f);
        _builder.Play(tone);
        _builder.Play(tone);

        float[] heard = _builder.Render(4800);
        SoundMeters meters = new SoundMeters();
        _builder.Sound.TakeMeters(meters);

        float loudest = 0;
        for (int index = 0; index < heard.Length; index++)
        {
            MathF.Abs(heard[index]).Should().BeLessThanOrEqualTo(Limiter.FullScale);
        }

        for (int index = heard.Length - 960; index < heard.Length; index++)
        {
            loudest = MathF.Max(loudest, MathF.Abs(heard[index]));
        }

        loudest.Should().BeGreaterThan(0.9f, "the limiter holds the mix just under its ceiling");
        double lowest = double.MaxValue;
        double highest = double.MinValue;
        for (int frame = 4320; frame < 4800; frame++)
        {
            double mixed = 1.6 * Math.Sin(2 * Math.PI * 100 * frame / AudioFormat.SampleRate);
            if (Math.Abs(mixed) > 0.2)
            {
                double gain = heard[frame * 2] / mixed;
                lowest = Math.Min(lowest, gain);
                highest = Math.Max(highest, gain);
            }
        }

        (highest - lowest).Should().BeLessThan(0.05, "the tone is turned down whole, where clipping would flatten its peaks");
        meters.Limit.Should().BeApproximately(Limiter.FullScale / 1.6f, 0.01f);
    }

    [Fact]
    public void LeavesAMixUnderItsCeilingUntouched()
    {
        SoundClip clip = _builder.Constant(1000, 0.5f);
        _builder.Play(clip);
        _builder.Play(clip, left: 0.5f, right: 0.5f);

        float[] heard = _builder.Render(512);
        SoundMeters meters = new SoundMeters();
        _builder.Sound.TakeMeters(meters);

        heard.Should().OnlyContain(sample => sample == 0.75f);
        meters.Limit.Should().Be(1);
    }

    [Fact]
    public void GivesTheMixAMillisecondAndAHalfLateWhereTheLimiterReadsAhead()
    {
        using SoundManagerTestsBuilder ahead = new SoundManagerTestsBuilder();
        ahead.WithALimiterThatReadsAhead().Build();
        SoundClip clip = ahead.Constant(480, 0.25f);
        ahead.Play(clip);

        float[] heard = ahead.Render(512);

        heard[71 * 2].Should().Be(0);
        heard[72 * 2].Should().Be(0.25f);
    }

    [Fact]
    public void RaisesTheMixByTheLimitersInputAndHoldsItUnderTheCeilingItIsGiven()
    {
        SoundClip clip = _builder.Constant(96000, 0.25f);
        _builder.Play(clip);
        SetLimiterDecibels(6.0206f, 0);

        _builder.Render(512);
        float[] raised = _builder.Render(512);
        SetLimiterDecibels(12.0412f, -6.0206f);
        _builder.Render(512);
        float[] held = _builder.Render(512);

        raised[raised.Length - 2].Should().BeApproximately(0.5f, 0.0001f, "the input gain comes before the limiter");
        held.Should().OnlyContain(sample => sample <= 0.5f + 0.0001f);
        held[held.Length - 2].Should().BeApproximately(0.5f, 0.0001f);
    }

    [Fact]
    public void RampsTheLimitersInputAcrossABlockSoItNeverClicks()
    {
        SoundClip clip = _builder.Constant(96000, 0.25f);
        _builder.Play(clip);
        _builder.Render(512);
        SetLimiterDecibels(6.0206f, 0);

        float[] heard = _builder.Render(512);

        heard[0].Should().BeLessThan(0.26f);
        heard[heard.Length - 2].Should().BeApproximately(0.5f, 0.0001f);
        for (int index = 2; index < heard.Length; index += 2)
        {
            float step = heard[index] - heard[index - 2];
            step.Should().BeLessThan(0.01f);
        }
    }

    [Fact]
    public void BringsTheGainBackAfterALoudPassage()
    {
        SoundClip loud = _builder.Constant(480);
        SoundClip quiet = _builder.Constant(96000, 0.5f);
        _builder.Play(loud);
        _builder.Play(loud);
        _builder.Play(quiet, startFrame: 480);
        SoundMeters meters = new SoundMeters();

        _builder.Render(480);
        _builder.Sound.TakeMeters(meters);
        float limit = meters.Limit;
        float[] later = _builder.Render(TimeSpan.FromSeconds(1.5));

        limit.Should().BeLessThan(0.6f);
        later[later.Length - 2].Should().Be(0.5f, "the release has brought the gain back to unity");
    }

    [Fact]
    public void StopsAVoiceOnAScheduledFrame()
    {
        SoundClip clip = _builder.Constant(5000);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Sound.StopAt(voice, 700, 0);

        float[] heard = _builder.Render(710);

        heard[699 * 2].Should().Be(1);
        heard[700 * 2].Should().Be(0);
    }

    [Fact]
    public void FadesAVoiceOutFromAScheduledFrame()
    {
        SoundClip clip = _builder.Constant(5000);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Sound.StopAt(voice, 300, 100);

        float[] heard = _builder.Render(410);

        heard[299 * 2].Should().Be(1);
        heard[350 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[405 * 2].Should().Be(0);
    }

    [Fact]
    public void NeverSoundsAVoiceStoppedOnTheFrameItStarts()
    {
        SoundClip clip = _builder.Constant(5000);
        VoiceHandle voice = _builder.Play(clip, startFrame: 400);
        _builder.Sound.StopAt(voice, 400, 0);

        float[] heard = _builder.Render(600);

        heard.Should().OnlyContain(sample => sample == 0);
        _builder.TakeFinished().Should().Equal(voice);
    }

    [Fact]
    public void FadesAVoiceInFromItsStart()
    {
        SoundClip clip = _builder.Constant(5000);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Music);
        voice.StartFrame = 100;
        voice.FadeInFrames = 200;
        _builder.Sound.Play(clip, in voice);

        float[] heard = _builder.Render(400);

        heard[100 * 2].Should().Be(0);
        heard[200 * 2].Should().BeApproximately(0.5f, 0.02f);
        heard[350 * 2].Should().Be(1);
    }

    [Fact]
    public void StartsALateVoiceWhereItWouldHaveBeen()
    {
        SoundClip ramp = _builder.Ramp(5000);
        _builder.Render(1024);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Music);
        voice.StartFrame = 400;
        voice.CatchUp = true;
        _builder.Sound.Play(ramp, in voice);

        float[] heard = _builder.Render(4);

        heard[0].Should().BeApproximately(0.624f, 0.0001f, "it was put 624 frames ago");
    }

    [Fact]
    public void StartsALateVoiceFromItsBeginningUnlessItCatchesUp()
    {
        SoundClip ramp = _builder.Ramp(5000);
        _builder.Render(1024);
        _builder.Play(ramp, startFrame: 400);

        float[] heard = _builder.Render(4);

        heard[2].Should().BeApproximately(0.001f, 0.0001f);
    }

    [Fact]
    public void TakesACommandAtTheNextBlockWhenTheLastWasHandedOutInPart()
    {
        SoundClip clip = _builder.Constant(5000);
        _builder.Render(100);
        _builder.Play(clip);

        float[] rest = _builder.Render(156);
        float[] next = _builder.Render(4);

        rest.Should().OnlyContain(sample => sample == 0, "the block was mixed before the voice was asked for");
        next[0].Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(255)]
    public void HearsASteadyVoiceSampleForSampleAtItsGains(int start)
    {
        float[] samples = SoundManagerTestsBuilder.Tone(2000, 440, 0.5f);
        SoundClip clip = _builder.Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
        _builder.Play(clip, left: 0.7f, right: 0.3f, startFrame: start);

        float[] heard = _builder.Render(1500);

        for (int frame = start; frame < 1500; frame++)
        {
            float sample = samples[frame - start];
            heard[frame * 2].Should().Be(sample * 0.7f);
            heard[(frame * 2) + 1].Should().Be(sample * 0.3f);
        }
    }

    [Fact]
    public void ReportsTheLoudestSampleOfAVoiceAndItsBus()
    {
        float[] samples = new float[1000];
        Array.Fill(samples, 0.25f);
        samples[301] = -0.9f;
        SoundClip clip = _builder.Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
        VoiceHandle voice = _builder.Play(clip, left: 0.5f, right: 0.25f);
        SoundMeters meters = new SoundMeters();

        _builder.Render(512);
        _builder.Sound.TakeMeters(meters);
        float voicePeak = meters.GetPeak(voice);
        float busPeak = meters.BusPeaks[(int)AudioBusType.Effects];
        _builder.Sound.TakeMeters(meters);

        voicePeak.Should().Be(0.9f * 0.5f);
        busPeak.Should().Be(0.9f * 0.5f);
        meters.GetPeak(voice).Should().Be(0, "a take starts the peaks again");
    }

    [Fact]
    public void RingsTheWorldsBusesInTheRoomButNotTheMusic()
    {
        SoundClip click = _builder.Constant(64);
        _builder.Sound.SetReverb(1, 0.8f, 0.2f);
        _builder.Render(48000);
        _builder.Play(click, AudioBusType.Effects);
        _builder.Render(256);
        float effectsTail = Energy(_builder.Render(4096));
        _builder.Render(10 * AudioFormat.SampleRate);
        _builder.Play(click, AudioBusType.Music);
        _builder.Render(256);
        float musicTail = Energy(_builder.Render(4096));

        effectsTail.Should().BeGreaterThan(1, "the effects ring on after the click");
        musicTail.Should().BeLessThan(effectsTail / 100, "music is not in the room");
    }

    [Fact]
    public void ForgetsABigRoomsTailOnceTheRoomIsLeft()
    {
        SoundClip burst = _builder.Noise(4800, 0.5f);
        _builder.Sound.SetReverb(1, 1, 0);
        _builder.Render(AudioFormat.SampleRate);
        _builder.Play(burst, AudioBusType.Effects);
        float ringing = Energy(_builder.Render(AudioFormat.SampleRate / 2));

        _builder.Sound.SetReverb(0, 1, 0);
        _builder.Render(4 * AudioFormat.SampleRate);
        float outdoors = Energy(_builder.Render(AudioFormat.SampleRate / 2));
        _builder.Sound.SetReverb(1, 1, 0);
        float back = Energy(_builder.Render(2 * AudioFormat.SampleRate));

        ringing.Should().BeGreaterThan(100, "the hall rings with the burst");
        outdoors.Should().Be(0, "no room, no tail");
        back.Should().BeLessThan(0.0001f, "a room entered later holds nothing of a sound made seconds before");
    }

    [Fact]
    public void AFrameOfPlayingAllocatesNothing()
    {
        SoundClip clip = _builder.Constant(100);
        float[] output = new float[512 * 2];
        SoundMeters meters = new SoundMeters();
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        for (int warm = 0; warm < 10; warm++)
        {
            PlayAFrame(clip, in voice, output, meters);
        }

        long allocated = Allocations.Least(() =>
        {
            for (int frame = 0; frame < 200; frame++)
            {
                PlayAFrame(clip, in voice, output, meters);
            }
        });

        allocated.Should().Be(0);
    }

    /// <summary>The largest change from one sample to the next, the first measured from the sample before the block.</summary>
    private static float LargestStep(float[] samples, float before)
    {
        float largest = 0;
        float last = before;
        for (int index = 0; index < samples.Length; index++)
        {
            float step = MathF.Abs(samples[index] - last);
            largest = MathF.Max(largest, step);
            last = samples[index];
        }

        return largest;
    }

    private static float Energy(float[] samples)
    {
        float sum = 0;
        for (int index = 0; index < samples.Length; index++)
        {
            sum += MathF.Abs(samples[index]);
        }

        return sum;
    }

    private void SetLimiterDecibels(float input, float ceiling)
    {
        _builder.Sound.Settings.LimiterInput.Set(input);
        _builder.Sound.Settings.LimiterCeiling.Set(ceiling);
    }

    private void PlayAFrame(SoundClip clip, in VoiceDescription voice, float[] output, SoundMeters meters)
    {
        VoiceHandle handle = _builder.Sound.Play(clip, in voice);
        _builder.Sound.SetVoice(handle, 0.5f, 0.5f);
        _builder.Sound.Render(output);
        _builder.Sound.TakeMeters(meters);
        _builder.Sound.Update();
    }

#if DEBUG
    [Fact]
    public void TakesCommandsOnTheMainThreadOnlyInDevelopmentBuilds()
    {
        SoundClip clip = _builder.Constant(480);
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => _builder.Play(clip)));
        other.Start();
        other.Join();

        thrown.Should().BeOfType<InvalidOperationException>("the command queue takes one writer");
    }
#endif
}
