using System.Numerics;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class SpatialVoiceTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HearsASoundToTheRightLouderInTheRightEar(bool headRelated)
    {
        BuildFor(headRelated);

        double[] ears = Hear(new Vector3(1, 0, 0), 1);

        ears[1].Should().BeGreaterThan(ears[0] * 1.5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HearsASoundToTheLeftLouderInTheLeftEar(bool headRelated)
    {
        BuildFor(headRelated);

        double[] ears = Hear(new Vector3(-1, 0, 0), 1);

        ears[0].Should().BeGreaterThan(ears[1] * 1.5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ScalesTheSoundByTheGainItIsGiven(bool headRelated)
    {
        BuildFor(headRelated);

        double[] full = Hear(new Vector3(0, 0, -1), 1);
        double[] half = Hear(new Vector3(0, 0, -1), 0.5f);

        half[0].Should().BeApproximately(full[0] / 2, full[0] * 0.01);
        half[1].Should().BeApproximately(full[1] / 2, full[1] * 0.01);
    }

    [Fact]
    public void CountsSteamAudiosMemoryUnderSoundUntilItIsReleased()
    {
        BuildFor(true);
        MemoryStatistics statistics = new MemoryStatistics();
        _builder.Memory.GetStatistics(ref statistics);
        long held = statistics.GetNativeBytes(MemoryTagType.Sound);

        _builder.Sound.Dispose();

        held.Should().BeGreaterThan(1000000, "Steam Audio holds its HRTF and an effect for every voice slot");
        _builder.Memory.GetStatistics(ref statistics);
        statistics.GetNativeBytes(MemoryTagType.Sound).Should().Be(0);
        statistics.GetNativeCount(MemoryTagType.Sound).Should().Be(0);
    }

    [Fact]
    public void PansASoundAheadEvenlyAndNeverIntoOneEarAlone()
    {
        _builder.WithPanning().Build();

        double[] ahead = Hear(new Vector3(0, 0, -1), 1);
        double[] right = Hear(new Vector3(1, 0, 0), 1);

        ahead[0].Should().BeApproximately(ahead[1], ahead[0] * 0.0001);
        right[0].Should().BeGreaterThan(right[1] * 0.1, "a pan never takes a sound wholly from one ear");
    }

    [Fact]
    public void EndsWithItsClipAndTellsOfIt()
    {
        _builder.WithPanning().Build();
        SoundClip clip = _builder.Constant(1000);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Spatial = true;
        voice.StartFrame = 100;
        VoiceHandle handle = _builder.Sound.Play(clip, in voice);

        float[] heard = _builder.Render(2048);

        heard[99 * 2].Should().Be(0);
        heard[100 * 2].Should().BeGreaterThan(0.5f);
        heard[1099 * 2].Should().BeGreaterThan(0.5f);
        heard[1100 * 2].Should().Be(0);
        _builder.TakeFinished().Should().Equal(handle);
    }

    private void BuildFor(bool headRelated)
    {
        if (!headRelated)
        {
            _builder.WithPanning();
        }

        SoundManager sound = _builder.Build();
        if (headRelated)
        {
            Assert.SkipUnless(sound.IsHeadRelated, "Steam Audio's library is not built here.");
        }
    }

    /// <summary>The summed size of what each ear hears of quiet noise (so the limiter never meets it) from a direction, over most of a second.</summary>
    private double[] Hear(Vector3 direction, float gain)
    {
        SoundClip noise = _builder.Noise(48000, 0.2f);
        VoiceDescription voice = new VoiceDescription(AudioBusType.Effects);
        voice.Spatial = true;
        VoiceHandle handle = _builder.Sound.Play(noise, in voice);
        _builder.Sound.SetDirection(handle, direction, gain);
        float[] heard = _builder.Render(40 * AudioFormat.BlockFrames);
        _builder.Sound.Stop(handle, 0);
        _builder.Render(AudioFormat.BlockFrames);
        _builder.Sound.Update();
        noise.Dispose();
        double left = 0;
        double right = 0;
        for (int frame = 0; frame < heard.Length / 2; frame++)
        {
            left += Math.Abs(heard[frame * 2]);
            right += Math.Abs(heard[(frame * 2) + 1]);
        }

        return new double[] { left, right };
    }
}
