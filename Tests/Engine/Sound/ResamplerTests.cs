using Straylight.Engine.Sound.Clips;

namespace Straylight.Engine.Sound.Tests;

public sealed class ResamplerTests
{
    [Theory]
    [InlineData(44100, 44100, 48000, 48000)]
    [InlineData(4, 44100, 48000, 4)]
    [InlineData(1, 8000, 48000, 6)]
    [InlineData(1, 96000, 48000, 1)]
    [InlineData(96000, 96000, 48000, 48000)]
    [InlineData(0, 44100, 48000, 0)]
    public void GivesAClipTheFramesThatLastAsLongAtTheNewRate(int frames, int fromRate, int toRate, int expected)
    {
        int count = Resampler.GetFrames(frames, fromRate, toRate);

        count.Should().Be(expected);
    }

    [Theory]
    [InlineData(44100, 1000)]
    [InlineData(44100, 10000)]
    [InlineData(22050, 5000)]
    [InlineData(32000, 1000)]
    [InlineData(11025, 1000)]
    [InlineData(47999, 1000)]
    [InlineData(96000, 1000)]
    [InlineData(88200, 15000)]
    public void GivesTheToneThatWasThereAtTheNewRate(int fromRate, double hertz)
    {
        float[] tone = Tone(fromRate / 10, fromRate, hertz, 0);

        float[] heard = Resample(tone, 1, fromRate);

        int edge = 256;
        for (int frame = edge; frame < heard.Length - edge; frame++)
        {
            double expected = 0.5 * Math.Sin(2 * Math.PI * hertz * frame / 48000.0);
            heard[frame].Should().BeApproximately((float)expected, 0.002f);
        }
    }

    [Fact]
    public void KeepsTheLevelOfWhatIsHighWhereBlendingNeighboursLosesAThird()
    {
        float[] tone = Tone(4410, 44100, 15000, 0);

        float[] heard = Resample(tone, 1, 44100);

        double decibels = 20 * Math.Log10(Level(heard, 256) / Level(tone, 256));
        decibels.Should().BeInRange(-0.1, 0.1);
    }

    [Fact]
    public void LeavesOutWhatTheNewRateCannotHold()
    {
        float[] tone = Tone(9600, 96000, 30000, 0);

        float[] heard = Resample(tone, 1, 96000);

        double decibels = 20 * Math.Log10(Level(heard, 256) / Level(tone, 256));
        decibels.Should().BeLessThan(-70);
    }

    [Fact]
    public void KeepsASteadyLevelToTheVeryEnds()
    {
        float[] level = new float[441];
        Array.Fill(level, 0.25f);

        float[] heard = Resample(level, 1, 44100);

        heard.Should().HaveCount(480);
        heard.Should().OnlyContain(sample => Math.Abs(sample - 0.25f) < 0.0001f);
    }

    [Fact]
    public void KeepsEachEarToItself()
    {
        float[] left = Tone(4410, 44100, 1000, 0);
        float[] pair = new float[left.Length * 2];
        for (int frame = 0; frame < left.Length; frame++)
        {
            pair[frame * 2] = left[frame];
            pair[(frame * 2) + 1] = 0.125f;
        }

        float[] alone = Resample(left, 1, 44100);
        float[] heard = Resample(pair, 2, 44100);

        heard.Should().HaveCount(alone.Length * 2);
        for (int frame = 0; frame < alone.Length; frame++)
        {
            heard[frame * 2].Should().BeApproximately(alone[frame], 0.00001f);
            heard[(frame * 2) + 1].Should().BeApproximately(0.125f, 0.0001f);
        }
    }

    [Fact]
    public void LeavesALoopThatMetItselfMeetingItself()
    {
        float[] loop = Tone(44100, 44100, 100, 0);

        float[] heard = Resample(loop, 1, 44100);

        float largest = 0;
        for (int frame = 1000; frame < 2000; frame++)
        {
            largest = Math.Max(largest, Math.Abs(heard[frame] - heard[frame - 1]));
        }

        float seam = Math.Abs(heard[0] - heard[heard.Length - 1]);
        seam.Should().BeLessThan(largest * 1.1f, "the last sample is not pulled toward silence");
    }

    [Fact]
    public void MakesAShortClipOfAFewSamples()
    {
        float[] few = new float[] { 0.5f, 0.5f, 0.5f };

        float[] heard = Resample(few, 1, 8000);

        heard.Should().HaveCount(18);
        heard.Should().OnlyContain(sample => Math.Abs(sample - 0.5f) < 0.0001f);
    }

    [Theory]
    [InlineData(44100, 2)]
    [InlineData(47999, 1)]
    [InlineData(96000, 1)]
    public void GivesTheSameInStepsOfWhatIsThereSoFar(int fromRate, int channels)
    {
        float[] source = Tone(6000 * channels, fromRate, 900, 0);
        float[] whole = Resample(source, channels, fromRate);
        Resampler resampler = new Resampler(channels, fromRate, 48000);
        float[] steps = new float[whole.Length];
        // A clip's memory holds anything until it is decoded, so a sample read too soon may be no number.
        float[] there = new float[source.Length];
        Array.Fill(there, float.NaN);

        int frames = whole.Length / channels;
        for (int first = 0; first < frames; first += 500)
        {
            int count = Math.Min(500, frames - first);
            int reach = Math.Min(resampler.GetReach(first + count - 1), 6000);
            Array.Copy(source, there, reach * channels);
            resampler.Resample(there, first, steps.AsSpan(first * channels, count * channels));
        }

        steps.Should().Equal(whole);
    }

    private static float[] Resample(float[] source, int channels, int fromRate)
    {
        int frames = Resampler.GetFrames(source.Length / channels, fromRate, 48000);
        float[] into = new float[frames * channels];
        Resampler resampler = new Resampler(channels, fromRate, 48000);
        resampler.Resample(source, 0, into);
        return into;
    }

    private static float[] Tone(int frames, int rate, double hertz, double phase)
    {
        float[] tone = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            tone[frame] = (float)(0.5 * Math.Sin((2 * Math.PI * hertz * frame / rate) + phase));
        }

        return tone;
    }

    private static double Level(float[] samples, int edge)
    {
        double sum = 0;
        for (int index = edge; index < samples.Length - edge; index++)
        {
            sum += samples[index] * (double)samples[index];
        }

        return Math.Sqrt(sum / (samples.Length - (edge * 2)));
    }
}
