using System;
using System.Numerics.Tensors;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>
/// Changes a clip's length without changing its pitch, by waveform similarity overlap-add: windows of the clip are laid out at the
/// new spacing, each shifted a little to the place that continues the last one best. Done once when a clip is prepared (as music
/// does for a layer of another tempo), never on the sound thread.
/// </summary>
public static class TimeStretch
{
    private const float Quiet = 1e-9f;
    private const int Window = 2048;
    private const int Hop = Window / 2;
    private const int Search = 384;

    /// <summary>A new clip <paramref name="ratio"/> times as long (2 is twice as slow), at the clip's own rate and channels; the clip itself for a ratio of 1.</summary>
    public static SoundClip Stretch(SoundManager sound, SoundClip clip, double ratio)
    {
        if (ratio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "A stretch ratio is above zero.");
        }

        if (ratio == 1)
        {
            return clip;
        }

        int channels = clip.Channels;
        int inFrames = clip.Frames;
        int outFrames = Math.Max(1, (int)Math.Round(inFrames * ratio));
        ReadOnlySpan<float> samples = clip.Samples.AsSpan();
        if (Math.Abs(ratio - 1) < 1e-6 || inFrames < Window * 2)
        {
            float[] resampled = Resample(samples, channels, inFrames, outFrames);
            return sound.CreateClip(resampled, channels, AudioFormat.SampleRate);
        }

        float[] mono = MixDown(samples, channels, inFrames);
        float[] window = CreateWindow();
        float[] output = new float[(outFrames + Window) * channels];
        double analysisHop = Hop / ratio;
        int previous = 0;
        double nominal = 0;
        for (int outStart = 0; outStart < outFrames; outStart += Hop)
        {
            int start = 0;
            if (outStart > 0)
            {
                int target = previous + Hop;
                start = FindBest(mono, (int)Math.Round(nominal), target);
            }

            for (int frame = 0; frame < Window; frame++)
            {
                int source = start + frame;
                float weight = window[frame];
                if (outStart == 0 && frame < Hop)
                {
                    weight = 1;
                }

                for (int channel = 0; channel < channels; channel++)
                {
                    float value = 0;
                    if (source < inFrames)
                    {
                        value = samples[(source * channels) + channel];
                    }

                    output[((outStart + frame) * channels) + channel] += value * weight;
                }
            }

            previous = start;
            nominal += analysisHop;
        }

        ReadOnlySpan<float> trimmed = new ReadOnlySpan<float>(output, 0, outFrames * channels);
        return sound.CreateClip(trimmed, channels, AudioFormat.SampleRate);
    }

    private static int FindBest(ReadOnlySpan<float> mono, int nominal, int target)
    {
        int last = Math.Max(0, mono.Length - Window);
        int best = Math.Clamp(nominal, 0, last);
        if (target + Window > mono.Length)
        {
            return best;
        }

        ReadOnlySpan<float> wanted = mono.Slice(target, Window);
        int low = Math.Max(0, nominal - Search);
        int high = Math.Min(last, nominal + Search);
        float bestScore = float.MinValue;
        for (int candidate = low; candidate <= high; candidate++)
        {
            ReadOnlySpan<float> tried = mono.Slice(candidate, Window);
            float match = TensorPrimitives.Dot(wanted, tried);
            float energy = TensorPrimitives.SumOfSquares(tried);
            float score = match / MathF.Sqrt(energy + Quiet);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static float[] CreateWindow()
    {
        float[] window = new float[Window];
        for (int frame = 0; frame < Window; frame++)
        {
            window[frame] = (float)(0.5 - (0.5 * Math.Cos(2 * Math.PI * frame / Window)));
        }

        return window;
    }

    private static float[] MixDown(ReadOnlySpan<float> samples, int channels, int frames)
    {
        float[] mono = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            float sum = 0;
            for (int channel = 0; channel < channels; channel++)
            {
                sum += samples[(frame * channels) + channel];
            }

            mono[frame] = sum / channels;
        }

        return mono;
    }

    private static float[] Resample(ReadOnlySpan<float> samples, int channels, int inFrames, int frames)
    {
        float[] resampled = new float[frames * channels];
        for (int frame = 0; frame < frames; frame++)
        {
            int source = Math.Min(inFrames - 1, (int)((long)frame * inFrames / frames));
            for (int channel = 0; channel < channels; channel++)
            {
                resampled[(frame * channels) + channel] = samples[(source * channels) + channel];
            }
        }

        return resampled;
    }
}
