using System;
using System.Collections.Generic;
using System.Threading;

using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Makes the clips and keeps the ones not freed yet, so none outlives the Sound Manager; clips may be made on any thread.</summary>
internal sealed class ClipStore
{
    private readonly MemoryManager _memory;
    private readonly ResourceManager _resources;
    private readonly List<SoundClip> _clips = new List<SoundClip>();
    private readonly Lock _lock = new Lock();

    public ClipStore(MemoryManager memory, ResourceManager resources)
    {
        _memory = memory;
        _resources = resources;
        _resources.Changed += OnFileChanged;
    }

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _clips.Count;
            }
        }
    }

    /// <summary>Room for a clip's samples, which <see cref="Adopt"/> then makes a clip of.</summary>
    public NativeBuffer<float> Allocate(int samples)
    {
        return _memory.AllocateUncleared<float>(samples, MemoryTagType.Sound);
    }

    /// <summary>Gives back room taken by <see cref="Allocate"/> that never became a clip.</summary>
    public void Discard(ref NativeBuffer<float> samples)
    {
        _memory.Free(ref samples);
    }

    /// <summary>Makes a clip of samples it now owns, brought to the mixer's rate when they are at another.</summary>
    public SoundClip Adopt(NativeBuffer<float> samples, int channels, int sampleRate)
    {
        int frames = samples.Length / channels;
        if (sampleRate != AudioFormat.SampleRate && frames > 0)
        {
            int count = Resampler.GetFrames(frames, sampleRate, AudioFormat.SampleRate);
            NativeBuffer<float> resampled = Allocate(count * channels);
            Span<float> source = samples.AsSpan();
            Span<float> into = resampled.AsSpan();
            Resampler.Resample(source, channels, sampleRate, into, AudioFormat.SampleRate);
            Discard(ref samples);
            samples = resampled;
        }

        SoundClip clip = new SoundClip(this, samples, channels);
        lock (_lock)
        {
            _clips.Add(clip);
        }

        return clip;
    }

    /// <summary>A clip holding a copy of the samples, interleaved by channel; a sample that is not finite is copied as silence.</summary>
    public SoundClip Create(ReadOnlySpan<float> samples, int channels, int sampleRate)
    {
        if (channels != 1 && channels != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "A clip has one channel or two.");
        }

        if (sampleRate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "A clip's rate is above 0.");
        }

        if (samples.Length % channels != 0)
        {
            throw new ArgumentException("A stereo clip has a sample for each ear in every frame.", nameof(samples));
        }

        NativeBuffer<float> buffer = Allocate(samples.Length);
        Span<float> into = buffer.AsSpan();
        samples.CopyTo(into);
        if (!Finite.Is(samples))
        {
            Silence(into);
        }

        return Adopt(buffer, channels, sampleRate);
    }

    /// <summary>Has the Resource Manager forget a clip read from a file as it is disposed, so the next load reads the file again.</summary>
    public void Forget(string path, SoundClip clip)
    {
        _resources.Forget(path, clip);
    }

    // The Resource Manager dropped what it kept of the file, so its clip is let go here, once the voices playing it have ended.
    private void OnFileChanged(string path)
    {
        lock (_lock)
        {
            for (int index = _clips.Count - 1; index >= 0; index--)
            {
                SoundClip clip = _clips[index];
                if (ResourcePath.Comparer.Equals(clip.Path, path))
                {
                    clip.Dispose();
                }
            }
        }
    }

    // A sample that is not finite would end the mix it reached, so it is silence here, as in a clip read from a file.
    private static void Silence(Span<float> samples)
    {
        for (int index = 0; index < samples.Length; index++)
        {
            if (!Finite.Is(samples[index]))
            {
                samples[index] = 0;
            }
        }
    }

    public void Free(SoundClip clip)
    {
        lock (_lock)
        {
            _clips.Remove(clip);
        }

        clip.FreeSamples(_memory);
    }

    /// <summary>Frees every clip left, whoever still holds it.</summary>
    public void FreeAll()
    {
        _resources.Changed -= OnFileChanged;
        SoundClip[] left;
        lock (_lock)
        {
            left = _clips.ToArray();
            _clips.Clear();
        }

        for (int index = 0; index < left.Length; index++)
        {
            left[index].FreeSamples(_memory);
        }
    }
}
