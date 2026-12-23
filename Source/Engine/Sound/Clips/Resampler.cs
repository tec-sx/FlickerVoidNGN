using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Sound.Clips;

/// <summary>
/// Brings samples of another rate to the mixer's: each new sample is a sum of the old ones around its place,
/// weighed by a sinc under a Kaiser window, sixteen crossings to each side, which keeps what the old rate could hold (0.1 dB at
/// 15 kHz from 44.1 kHz, where blending two neighbours loses 3.4 dB) and leaves out what the new one cannot. The weights are worked
/// out once for a rate, for each place between two old samples the rates' ratio comes to (160 for 44.1 to 48 kHz), or for 512
/// places blended in pairs when it comes to more. Past its ends a clip counts as holding its first and last sample, so a steady
/// level stays to the very ends and a loop that met itself still does.
/// </summary>
internal sealed class Resampler
{
    /// <summary>The rates a clip may have: the weights grow with a higher one, and the samples with a lower one.</summary>
    public const int MinRate = 1000;
    public const int MaxRate = 768000;

    private const int Crossings = 16;
    private const int MostPhases = 512;
    private const double KaiserBeta = 9.0;

    public readonly int Channels;
    public readonly int FromRate;

    private readonly int _toRate;
    private readonly long _divisor;
    private readonly int _halfTaps;
    private readonly int _phases;
    private readonly bool _exact;

    // A row of weights for each place, each weight once for every channel so a row lies over the samples as they are kept.
    private readonly float[] _table;

    public Resampler(int channels, int fromRate, int toRate)
    {
        Channels = channels;
        FromRate = fromRate;
        _toRate = toRate;
        double scale = Math.Min(1.0, toRate / (double)fromRate);
        _halfTaps = (int)Math.Ceiling(Crossings / scale);
        _divisor = GreatestCommonDivisor(fromRate, toRate);
        long exactPhases = toRate / _divisor;
        _exact = exactPhases <= MostPhases;
        _phases = MostPhases;
        if (_exact)
        {
            _phases = (int)exactPhases;
        }

        int taps = _halfTaps * 2;
        _table = new float[(_phases + 1) * taps * channels];
        FillTable(_table, _phases, taps, _halfTaps, channels, scale);
    }

    public static bool IsRate(int sampleRate)
    {
        return sampleRate >= MinRate && sampleRate <= MaxRate;
    }

    /// <summary>The frames a clip of that many has at the new rate, to the nearest.</summary>
    public static int GetFrames(int frames, int fromRate, int toRate)
    {
        if (frames == 0)
        {
            return 0;
        }

        long scaled = ((long)frames * toRate) + (fromRate / 2);
        long count = scaled / fromRate;
        if (count < 1)
        {
            count = 1;
        }

        return (int)count;
    }

    /// <summary>How many of the old frames, from the first on, the new frame <paramref name="frame"/> is made of; the clip may have fewer.</summary>
    public int GetReach(int frame)
    {
        long whole = (long)frame * FromRate / _toRate;
        long reach = whole + _halfTaps + 1;
        return (int)Math.Min(reach, int.MaxValue);
    }

    /// <summary>
    /// Fills <paramref name="into"/> with the new frames from <paramref name="first"/> on, from all the samples at the old rate,
    /// interleaved by channel, of which only those up to the last frame's <see cref="GetReach"/> are read.
    /// </summary>
    public void Resample(ReadOnlySpan<float> source, int first, Span<float> into)
    {
        int channels = Channels;
        int count = into.Length / channels;
        int row = _halfTaps * 2 * channels;
        for (int index = 0; index < count; index++)
        {
            long place = (long)(first + index) * FromRate;
            long whole = place / _toRate;
            long rest = place % _toRate;
            long start = whole - _halfTaps + 1;
            float left = 0;
            float right = 0;
            if (_exact)
            {
                int phase = (int)(rest / _divisor);
                ReadOnlySpan<float> weights = new ReadOnlySpan<float>(_table, phase * row, row);
                Weigh(source, channels, start, weights, ref left, ref right);
            }
            else
            {
                double between = rest * (double)_phases / _toRate;
                int phase = (int)between;
                float blend = (float)(between - phase);
                ReadOnlySpan<float> lower = new ReadOnlySpan<float>(_table, phase * row, row);
                ReadOnlySpan<float> upper = new ReadOnlySpan<float>(_table, (phase + 1) * row, row);
                float upperLeft = 0;
                float upperRight = 0;
                Weigh(source, channels, start, lower, ref left, ref right);
                Weigh(source, channels, start, upper, ref upperLeft, ref upperRight);
                left += (upperLeft - left) * blend;
                right += (upperRight - right) * blend;
            }

            into[index * channels] = left;
            if (channels == 2)
            {
                into[(index * 2) + 1] = right;
            }
        }
    }

    /// <summary>Adds a row of weights laid over the samples from the frame <paramref name="start"/> on; those before the clip's start and past its end weigh its first and its last frame.</summary>
    private static void Weigh(ReadOnlySpan<float> source, int channels, long start, ReadOnlySpan<float> weights, ref float left, ref float right)
    {
        int frames = source.Length / channels;
        int taps = weights.Length / channels;
        int from = (int)Math.Max(start, 0);
        int to = (int)Math.Min(start + taps, frames);
        int skipped = (int)(from - start);
        if (to > from)
        {
            ReadOnlySpan<float> samples = source.Slice(from * channels, (to - from) * channels);
            ReadOnlySpan<float> over = weights.Slice(skipped * channels, samples.Length);
            Sum(samples, over, channels, ref left, ref right);
        }

        int before = Math.Min(skipped, taps);
        if (before > 0)
        {
            ReadOnlySpan<float> early = weights.Slice(0, before * channels);
            Hold(source, 0, early, channels, ref left, ref right);
        }

        // The last frame may not be decoded yet, and its memory hold no number, so it is read only where the row reaches past it.
        int reached = (int)Math.Max(to - start, 0);
        if (reached < taps)
        {
            ReadOnlySpan<float> late = weights.Slice(reached * channels);
            Hold(source, frames - 1, late, channels, ref left, ref right);
        }
    }

    /// <summary>Adds one frame under all the weights, as past the clip's ends.</summary>
    private static void Hold(ReadOnlySpan<float> source, int frame, ReadOnlySpan<float> weights, int channels, ref float left, ref float right)
    {
        float sum = 0;
        for (int index = 0; index < weights.Length; index += channels)
        {
            sum += weights[index];
        }

        int first = frame * channels;
        left += source[first] * sum;
        if (channels == 2)
        {
            right += source[first + 1] * sum;
        }
    }

    /// <summary>Adds the samples times their weights to each channel's sum, eight at a time where the processor can.</summary>
    private static void Sum(ReadOnlySpan<float> samples, ReadOnlySpan<float> weights, int channels, ref float left, ref float right)
    {
        int index = 0;
        int width = Vector<float>.Count;
        if (Vector.IsHardwareAccelerated && samples.Length >= width)
        {
            ref float firstSample = ref MemoryMarshal.GetReference(samples);
            ref float firstWeight = ref MemoryMarshal.GetReference(weights);
            Vector<float> sums = Vector<float>.Zero;
            int last = samples.Length - width;
            while (index <= last)
            {
                Vector<float> some = Vector.LoadUnsafe(ref firstSample, (nuint)index);
                Vector<float> weighed = Vector.LoadUnsafe(ref firstWeight, (nuint)index);
                sums += some * weighed;
                index += width;
            }

            for (int lane = 0; lane < width; lane++)
            {
                if (channels == 2 && (lane & 1) == 1)
                {
                    right += sums[lane];
                }
                else
                {
                    left += sums[lane];
                }
            }
        }

        while (index < samples.Length)
        {
            float weighed = samples[index] * weights[index];
            if (channels == 2 && (index & 1) == 1)
            {
                right += weighed;
            }
            else
            {
                left += weighed;
            }

            index++;
        }
    }

    /// <summary>The weights of each place between two old samples, each place's summing to 1 so a steady level stays as it is.</summary>
    private static void FillTable(float[] table, int phases, int taps, int halfTaps, int channels, double scale)
    {
        double window = BesselZero(KaiserBeta);
        double[] weights = new double[taps];
        for (int phase = 0; phase <= phases; phase++)
        {
            double fraction = phase / (double)phases;
            double sum = 0;
            for (int tap = 0; tap < taps; tap++)
            {
                double distance = tap - halfTaps + 1 - fraction;
                double across = distance / halfTaps;
                double weight = 0;
                if (Math.Abs(across) < 1)
                {
                    double shape = Math.Sqrt(1 - (across * across));
                    double kaiser = BesselZero(KaiserBeta * shape) / window;
                    weight = Sinc(distance * scale) * kaiser;
                }

                weights[tap] = weight;
                sum += weight;
            }

            int start = phase * taps * channels;
            for (int tap = 0; tap < taps; tap++)
            {
                float weight = (float)(weights[tap] / sum);
                for (int channel = 0; channel < channels; channel++)
                {
                    table[start + (tap * channels) + channel] = weight;
                }
            }
        }
    }

    private static double Sinc(double value)
    {
        if (Math.Abs(value) < 1e-9)
        {
            return 1;
        }

        double angle = Math.PI * value;
        return Math.Sin(angle) / angle;
    }

    /// <summary>The modified Bessel function of the first kind and order 0, by its series.</summary>
    private static double BesselZero(double value)
    {
        double sum = 1;
        double term = 1;
        double half = value / 2;
        for (int step = 1; step < 64; step++)
        {
            double ratio = half / step;
            term *= ratio * ratio;
            sum += term;
            if (term < sum * 1e-12)
            {
                break;
            }
        }

        return sum;
    }

    private static long GreatestCommonDivisor(long a, long b)
    {
        while (b != 0)
        {
            long rest = a % b;
            a = b;
            b = rest;
        }

        return a;
    }
}
