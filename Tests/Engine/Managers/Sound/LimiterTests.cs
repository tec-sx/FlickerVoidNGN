using Straylight.Engine.Managers.Sound.Mixing;

namespace Straylight.Engine.Managers.Sound.Tests;

public sealed class LimiterTests
{
    private const int Ahead = Limiter.AheadFrames;

    [Fact]
    public void ReadsAMillisecondAndAHalfAhead()
    {
        Ahead.Should().Be(72);
    }

    [Fact]
    public void GivesAQuietMixAsMixedOnlyLater()
    {
        Limiter limiter = new Limiter(true);
        float[] mix = new float[1024];
        mix[10 * 2] = 0.5f;
        mix[(250 * 2) + 1] = -0.25f;
        mix[300 * 2] = 0.125f;

        float[] heard = Process(limiter, mix);

        heard[(10 + Ahead) * 2].Should().Be(0.5f);
        heard[((250 + Ahead) * 2) + 1].Should().Be(-0.25f, "what one block held back comes first in the next");
        heard[(300 + Ahead) * 2].Should().Be(0.125f);
        heard.Count(sample => sample != 0).Should().Be(3);
    }

    [Fact]
    public void TurnsTheGainDownAheadOfAPeakSoTheFirstRiseIsNotCutFlat()
    {
        Limiter limiter = new Limiter(true);
        float[] mix = Level(1024, 0.5f);
        for (int frame = 300; frame < 1024; frame++)
        {
            mix[frame * 2] = 2;
            mix[(frame * 2) + 1] = 2;
        }

        float[] heard = Process(limiter, mix);

        int arrives = 300 + Ahead;
        heard[(arrives - Ahead - 1) * 2].Should().Be(0.5f, "nothing is turned down before the peak is seen");
        heard[arrives * 2].Should().BeApproximately(1, 0.0001f);
        float largest = 0;
        for (int frame = arrives - Ahead; frame < arrives; frame++)
        {
            float before = heard[(frame - 1) * 2];
            float now = heard[frame * 2];
            now.Should().BeLessThan(before, "the gain comes down a little with every frame");
            largest = Math.Max(largest, before - now);
        }

        largest.Should().BeLessThan(0.25f / Ahead * 1.01f, "half the gain is taken off in even steps");
    }

    [Fact]
    public void NeverLetsASampleOverTheCeiling()
    {
        Limiter limiter = new Limiter(true);
        limiter.Ceiling = 0.5f;
        float[] mix = new float[512 * 40];
        Random random = new Random(7);
        for (int index = 0; index < mix.Length; index++)
        {
            double loud = 1 + (3 * Math.Sin(index * 0.0003));
            mix[index] = (float)(((random.NextDouble() * 2) - 1) * loud);
        }

        float[] heard = Process(limiter, mix);

        heard.Should().OnlyContain(sample => Math.Abs(sample) <= 0.5f + 0.000001f);
    }

    [Fact]
    public void BringsTheGainBackAfterTheHoldAndThenGivesTheMixAsMixed()
    {
        Limiter limiter = new Limiter(true);
        float[] mix = Level(72000, 0.5f);
        mix[100 * 2] = 2;

        float[] heard = Process(limiter, mix);

        heard[(100 + Ahead) * 2].Should().BeApproximately(1, 0.0001f);
        heard[(100 + Ahead + 700) * 2].Should().BeApproximately(0.25f, 0.0001f, "the gain holds for a moment after the peak");
        heard[70000 * 2].Should().Be(0.5f, "a second after the hold the cut is let go of");
    }

    [Fact]
    public void ForgetsWhatItHeldBackWhenStartedAgain()
    {
        Limiter limiter = new Limiter(true);
        float[] mix = Level(256, 2);
        Process(limiter, mix);

        limiter.StartAgain();
        float[] heard = Process(limiter, new float[512]);

        heard.Should().OnlyContain(sample => sample == 0);
    }

    [Fact]
    public void WithoutReadingAheadGivesTheMixAtOnce()
    {
        Limiter limiter = new Limiter(false);
        float[] mix = Level(256, 0.5f);
        mix[40 * 2] = 2;

        float[] heard = Process(limiter, mix);

        heard[0].Should().Be(0.5f);
        heard[40 * 2].Should().BeApproximately(1, 0.0001f);
        heard[39 * 2].Should().Be(0.5f);
    }

    private static float[] Level(int frames, float level)
    {
        float[] mix = new float[frames * 2];
        Array.Fill(mix, level);
        return mix;
    }

    private static float[] Process(Limiter limiter, float[] mix)
    {
        float[] heard = (float[])mix.Clone();
        for (int start = 0; start < heard.Length; start += 512)
        {
            int length = Math.Min(512, heard.Length - start);
            Span<float> block = new Span<float>(heard, start, length);
            limiter.Process(block);
        }

        return heard;
    }
}
