using System;
using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>
/// Brings a clip of another rate to the mixer's once, as it is made: each new sample is a sum of the old ones around its place,
/// weighed by a sinc under a Kaiser window, sixteen crossings to each side, which keeps what the old rate could hold (0.1 dB at
/// 15 kHz from 44.1 kHz, where blending two neighbours loses 3.4 dB) and leaves out what the new one cannot. The weights are worked
/// out once for each place between two old samples the rates' ratio comes to (160 for 44.1 to 48 kHz), or for 512 places blended in
/// pairs when it comes to more. Past its ends a clip counts as holding its first and last sample, so a steady level stays to the
/// very ends and a loop that met itself still does.
/// </summary>
internal static class Resampler
{
    private const int Crossings = 16;
    private const int MostPhases = 512;
    private const double KaiserBeta = 9.0;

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

    /// <summary>Fills <paramref name="into"/>, sized by <see cref="GetFrames"/>, from the samples at the old rate, interleaved by channel.</summary>
    public static void Resample(ReadOnlySpan<float> source, int channels, int fromRate, Span<float> into, int toRate)
    {
        int frames = source.Length / channels;
        int outFrames = into.Length / channels;
        if (frames == 0)
        {
            into.Clear();
            return;
        }

        double scale = Math.Min(1.0, toRate / (double)fromRate);
        int halfTaps = (int)Math.Ceiling(Crossings / scale);
        int taps = halfTaps * 2;
        int row = taps * channels;
        long divisor = GreatestCommonDivisor(fromRate, toRate);
        long exactPhases = toRate / divisor;
        bool exact = exactPhases <= MostPhases;
        int phases = MostPhases;
        if (exact)
        {
            phases = (int)exactPhases;
        }

        // A row of weights for each place, each weight once for every channel so a row lies over the samples as they are kept,
        // and one row more at the end to blend two rows into.
        float[] table = ArrayPool<float>.Shared.Rent((phases + 2) * row);
        try
        {
            FillTable(table, phases, taps, halfTaps, channels, scale);
            Span<float> blended = new Span<float>(table, (phases + 1) * row, row);
            int lastFrame = frames - 1;
            for (int frame = 0; frame < outFrames; frame++)
            {
                long place = (long)frame * fromRate;
                long whole = place / toRate;
                long rest = place % toRate;
                ReadOnlySpan<float> weights;
                if (exact)
                {
                    int phase = (int)(rest / divisor);
                    weights = new ReadOnlySpan<float>(table, phase * row, row);
                }
                else
                {
                    double between = rest * (double)phases / toRate;
                    int phase = (int)between;
                    float blend = (float)(between - phase);
                    ReadOnlySpan<float> lower = new ReadOnlySpan<float>(table, phase * row, row);
                    ReadOnlySpan<float> upper = new ReadOnlySpan<float>(table, (phase + 1) * row, row);
                    for (int index = 0; index < row; index++)
                    {
                        blended[index] = lower[index] + ((upper[index] - lower[index]) * blend);
                    }

                    weights = blended;
                }

                long first = whole - halfTaps + 1;
                int from = (int)Math.Max(first, 0);
                int to = (int)Math.Min(first + taps, frames);
                int skipped = (int)(from - first);
                float left = 0;
                float right = 0;
                if (to > from)
                {
                    ReadOnlySpan<float> samples = source.Slice(from * channels, (to - from) * channels);
                    ReadOnlySpan<float> over = weights.Slice(skipped * channels, samples.Length);
                    Sum(samples, over, channels, ref left, ref right);
                }

                // The weights that fall before the clip's start and past its end weigh its first and its last frame.
                float before = 0;
                for (int tap = 0; tap < skipped && tap < taps; tap++)
                {
                    before += weights[tap * channels];
                }

                float after = 0;
                int reached = (int)Math.Max(to - first, 0);
                for (int tap = reached; tap < taps; tap++)
                {
                    after += weights[tap * channels];
                }

                left += (source[0] * before) + (source[lastFrame * channels] * after);
                into[frame * channels] = left;
                if (channels == 2)
                {
                    right += (source[1] * before) + (source[(lastFrame * 2) + 1] * after);
                    into[(frame * 2) + 1] = right;
                }
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(table);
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
        double[] rented = ArrayPool<double>.Shared.Rent(taps);
        Span<double> weights = new Span<double>(rented, 0, taps);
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

        ArrayPool<double>.Shared.Return(rented);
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
