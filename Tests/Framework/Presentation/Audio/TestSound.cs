using System;
using Straylight.Engine;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio.Tests;

/// <summary>An Engine with only a Sound Manager and no device, whose clips tests make from numbers.</summary>
internal sealed class TestSound : IDisposable
{
    private readonly EngineCore _engine;

    public TestSound()
    {
        EngineOptions options = new EngineOptions();
        options.ManualTime = true;
        options.Workers = 0;
        SoundOptions sound = new SoundOptions();
        sound.LimiterReadsAhead = false;
        options.Sound = sound;
        _engine = EngineCore.Create(options);
    }

    public SoundManager Sound
    {
        get
        {
            return _engine.Sound!;
        }
    }

    /// <summary>A mono clip at the mixer's rate holding 1 throughout.</summary>
    public SoundClip Constant(int frames)
    {
        float[] samples = new float[frames];
        Array.Fill(samples, 1f);
        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>A mono clip at the mixer's rate rising by a thousandth each frame from 0.</summary>
    public SoundClip Ramp(int frames)
    {
        float[] samples = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            samples[i] = i / 1000f;
        }

        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    /// <summary>A mono sine of half scale.</summary>
    public SoundClip Sine(double hertz, double seconds)
    {
        int frames = (int)(seconds * AudioFormat.SampleRate);
        float[] samples = new float[frames];
        for (int frame = 0; frame < frames; frame++)
        {
            samples[frame] = (float)(0.5 * Math.Sin(2 * Math.PI * hertz * frame / AudioFormat.SampleRate));
        }

        return Sound.CreateClip(samples, 1, AudioFormat.SampleRate);
    }

    public void Dispose()
    {
        _engine.Dispose();
    }
}
