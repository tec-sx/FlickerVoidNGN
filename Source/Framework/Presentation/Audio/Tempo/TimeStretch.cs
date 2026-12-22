using System;
using System.Numerics.Tensors;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>
/// Changes a clip's length without changing its pitch, by waveform similarity overlap-add: windows of the clip are laid out at the
/// new spacing, each shifted a little to the place that continues the last one best. It fills the new clip in the background, a
/// window at a time, and has the old one decoded no further than it reads.
/// </summary>
public sealed class TimeStretch : ClipFiller
{
    private const float Quiet = 1e-9f;
    private const int Window = 2048;
    private const int Hop = Window / 2;
    private const int Search = 384;
    private const int NearFrames = Window + (Search * 2);

    private readonly SoundClip _clip;
    private readonly double _ratio;
    private readonly float[] _window = new float[Window];
    private readonly float[] _read;
    private readonly float[] _wanted = new float[Window];
    private readonly float[] _near = new float[NearFrames];
    private int _previous;

    private TimeStretch(SoundClip clip, double ratio)
    {
        _clip = clip;
        _ratio = ratio;
        _read = new float[NearFrames * clip.Channels];
        for (int frame = 0; frame < Window; frame++)
        {
            _window[frame] = (float)(0.5 - (0.5 * Math.Cos(2 * Math.PI * frame / Window)));
        }
    }

    /// <summary>A new clip <paramref name="ratio"/> times as long (2 is twice as slow), at the clip's own rate and channels; the clip itself for a ratio of 1, to a millionth.</summary>
    public static SoundClip Stretch(SoundManager sound, SoundClip clip, double ratio)
    {
        if (ratio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "A stretch ratio is above zero.");
        }

        if (Math.Abs(ratio - 1) < 1e-6)
        {
            return clip;
        }

        int channels = clip.Channels;
        int frames = Math.Max(1, (int)Math.Round(clip.Frames * ratio));
        if (clip.Frames < Window * 2)
        {
            float[] resampled = Resample(clip, frames);
            return sound.CreateClip(resampled, channels, AudioFormat.SampleRate);
        }

        TimeStretch stretch = new TimeStretch(clip, ratio);
        return sound.CreateClip(stretch, channels, frames);
    }

    /// <summary>Lays out the next window: its rising half ends the frames before it, its falling half waits for the next window's.</summary>
    public override int Fill(Span<float> samples, int ready)
    {
        int channels = _clip.Channels;
        int start = 0;
        if (ready > 0)
        {
            double nominal = ready / _ratio;
            start = FindBest((int)Math.Round(nominal), _previous + Hop);
        }

        Span<float> read = new Span<float>(_read, 0, Window * channels);
        int got = _clip.Read(start, read);
        if (got == 0)
        {
            return 0;
        }

        int frames = Math.Min(got, (samples.Length / channels) - ready);
        Span<float> into = samples.Slice(ready * channels, frames * channels);
        for (int frame = 0; frame < frames; frame++)
        {
            float weight = _window[frame];
            if (ready == 0 && frame < Hop)
            {
                weight = 1;
            }

            for (int channel = 0; channel < channels; channel++)
            {
                int index = (frame * channels) + channel;
                into[index] += read[index] * weight;
            }
        }

        _previous = start;
        return Hop;
    }

    public override void Dispose()
    {
    }

    /// <summary>The start near <paramref name="nominal"/> whose window is most like the one at <paramref name="target"/>, which would go on from the last without a seam.</summary>
    private int FindBest(int nominal, int target)
    {
        int last = _clip.Frames - Window;
        int best = Math.Clamp(nominal, 0, last);
        if (target > last)
        {
            return best;
        }

        int low = Math.Max(0, nominal - Search);
        int high = Math.Min(last, nominal + Search);
        if (high < low)
        {
            return best;
        }

        ReadMono(target, _wanted, Window);
        ReadMono(low, _near, high - low + Window);
        ReadOnlySpan<float> wanted = _wanted;
        ReadOnlySpan<float> near = _near;
        float bestScore = float.MinValue;
        for (int candidate = low; candidate <= high; candidate++)
        {
            ReadOnlySpan<float> tried = near.Slice(candidate - low, Window);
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

    private void ReadMono(int start, float[] into, int frames)
    {
        int channels = _clip.Channels;
        Span<float> read = new Span<float>(_read, 0, frames * channels);
        int got = _clip.Read(start, read);
        for (int frame = 0; frame < got; frame++)
        {
            float sum = 0;
            for (int channel = 0; channel < channels; channel++)
            {
                sum += read[(frame * channels) + channel];
            }

            into[frame] = sum / channels;
        }
    }

    // A clip too short to lay windows over is brought to its length by the nearest sample.
    private static float[] Resample(SoundClip clip, int frames)
    {
        int channels = clip.Channels;
        ReadOnlySpan<float> samples = clip.Samples.AsSpan();
        float[] resampled = new float[frames * channels];
        for (int frame = 0; frame < frames; frame++)
        {
            int source = Math.Min(clip.Frames - 1, (int)((long)frame * clip.Frames / frames));
            for (int channel = 0; channel < channels; channel++)
            {
                resampled[(frame * channels) + channel] = samples[(source * channels) + channel];
            }
        }

        return resampled;
    }
}
