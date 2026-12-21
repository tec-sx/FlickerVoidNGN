using System;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio.Tests;

namespace Straylight.Framework.Presentation.Audio.Tempo.Tests;

/// <summary>Stretches sines through a Sound Manager without a device, and measures what comes out.</summary>
internal sealed class TimeStretchTestsBuilder : IDisposable
{
    private readonly TestSound _sound = new TestSound();

    public SoundClip Sine(double hertz, double seconds)
    {
        return _sound.Sine(hertz, seconds);
    }

    public SoundClip Stretch(SoundClip clip, double ratio)
    {
        return TimeStretch.Stretch(_sound.Sound, clip, ratio);
    }

    /// <summary>The rising zero crossings a second over a stretch of a mono clip.</summary>
    public static double MeasureHertz(SoundClip clip, int from, int frames)
    {
        ReadOnlySpan<float> samples = clip.Samples.AsSpan();
        int crossings = 0;
        for (int frame = from + 1; frame < from + frames; frame++)
        {
            if (samples[frame - 1] < 0 && samples[frame] >= 0)
            {
                crossings++;
            }
        }

        return crossings * (double)AudioFormat.SampleRate / frames;
    }

    public static float Peak(SoundClip clip, int from, int frames)
    {
        ReadOnlySpan<float> samples = clip.Samples.AsSpan();
        float peak = 0;
        for (int i = from; i < from + frames; i++)
        {
            peak = MathF.Max(peak, MathF.Abs(samples[i]));
        }

        return peak;
    }

    public void Dispose()
    {
        _sound.Dispose();
    }
}
