using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>
/// Makes the clips and keeps the ones not freed yet, so none outlives the Sound Manager, and has the samples of the ones with a filler
/// made in the background; clips may be made on any thread.
/// </summary>
internal sealed class ClipStore
{
    private readonly MemoryManager _memory;
    private readonly ResourceManager _resources;
    private readonly ThreadManager _threads;
    private readonly LogCategory _log;
    private readonly List<SoundClip> _clips = new List<SoundClip>();
    private readonly List<SoundClip> _unfilled = new List<SoundClip>();
    private readonly List<Resampler> _resamplers = new List<Resampler>();
    private readonly Lock _lock = new Lock();
    private readonly ClipFillJob _fill;
    private int _nextToFill;
    private bool _fillStarted;

    public ClipStore(MemoryManager memory, ResourceManager resources, ThreadManager threads, LogCategory log)
    {
        _memory = memory;
        _resources = resources;
        _threads = threads;
        _log = log;
        _fill = new ClipFillJob(this);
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

    /// <summary>Makes a clip of samples it now owns, brought to the mixer's rate in the background when they are at another.</summary>
    public SoundClip Adopt(NativeBuffer<float> samples, int channels, int sampleRate)
    {
        if (sampleRate == AudioFormat.SampleRate || samples.Length == 0)
        {
            return Add(samples, channels, null);
        }

        return Resample(samples, channels, sampleRate, null);
    }

    /// <summary>Makes a clip of that many frames at a rate, whose samples the filler, now the clip's, makes in the background.</summary>
    public SoundClip Create(ClipFiller filler, int channels, int sampleRate, int frames)
    {
        if (sampleRate == AudioFormat.SampleRate || frames == 0)
        {
            return AddFilled(filler, channels, frames);
        }

        NativeBuffer<float> source = Allocate(frames * channels);
        return Resample(source, channels, sampleRate, filler);
    }

    /// <summary>The next clip in turn whose samples are not all made; null when every clip is whole.</summary>
    public SoundClip? TakeNextToFill()
    {
        lock (_lock)
        {
            while (_unfilled.Count > 0)
            {
                if (_nextToFill >= _unfilled.Count)
                {
                    _nextToFill = 0;
                }

                SoundClip clip = _unfilled[_nextToFill];
                if (!clip.IsReady)
                {
                    _nextToFill++;
                    return clip;
                }

                _unfilled.RemoveAt(_nextToFill);
            }

            return null;
        }
    }

    /// <summary>Has the clips that are not whole filled in the background, unless that goes on already.</summary>
    public void Fill()
    {
        lock (_lock)
        {
            if (_unfilled.Count > 0 && (!_fillStarted || _fill.IsDone))
            {
                _fillStarted = true;
                _threads.Start(_fill);
            }
        }
    }

    /// <summary>Tells of a clip whose filler failed at a frame, which leaves the rest of it silent.</summary>
    public void TellFailed(SoundClip clip, int frame, Exception exception)
    {
        string name = "A sound made in code";
        if (clip.Path != null)
        {
            name = clip.Path;
        }

        double seconds = frame / (double)AudioFormat.SampleRate;
        string message = string.Format(CultureInfo.InvariantCulture, "{0} is silent from {1:0.0} s on: {2}", name, seconds, exception.Message);
        _log.Write(LogLevel.Warning, message);
    }

    private SoundClip Resample(NativeBuffer<float> source, int channels, int sampleRate, ClipFiller? decoder)
    {
        Resampler resampler = FindResampler(channels, sampleRate);
        ResampledFiller filler = new ResampledFiller(resampler, source, decoder, _memory);
        int frames = Resampler.GetFrames(source.Length / channels, sampleRate, AudioFormat.SampleRate);
        return AddFilled(filler, channels, frames);
    }

    /// <summary>A clip of silence, which the filler then fills; the filler is let go when there is no room for it.</summary>
    private SoundClip AddFilled(ClipFiller filler, int channels, int frames)
    {
        NativeBuffer<float> samples;
        try
        {
            samples = _memory.Allocate<float>(frames * channels, MemoryTagType.Sound);
        }
        catch
        {
            filler.Dispose();
            throw;
        }

        return Add(samples, channels, filler);
    }

    /// <summary>The weights for a rate, worked out once.</summary>
    private Resampler FindResampler(int channels, int sampleRate)
    {
        lock (_lock)
        {
            for (int index = 0; index < _resamplers.Count; index++)
            {
                Resampler kept = _resamplers[index];
                if (kept.Channels == channels && kept.FromRate == sampleRate)
                {
                    return kept;
                }
            }

            Resampler made = new Resampler(channels, sampleRate, AudioFormat.SampleRate);
            _resamplers.Add(made);
            return made;
        }
    }

    private SoundClip Add(NativeBuffer<float> samples, int channels, ClipFiller? filler)
    {
        SoundClip clip = new SoundClip(this, samples, channels, filler);
        lock (_lock)
        {
            _clips.Add(clip);
            if (!clip.IsReady)
            {
                _unfilled.Add(clip);
            }
        }

        Fill();
        return clip;
    }

    /// <summary>A clip holding a copy of the samples, interleaved by channel; a sample that is not finite is copied as silence.</summary>
    public SoundClip Create(ReadOnlySpan<float> samples, int channels, int sampleRate)
    {
        if (channels != 1 && channels != 2)
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "A clip has one channel or two.");
        }

        if (!Resampler.IsRate(sampleRate))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, "A clip's rate is between 1,000 and 768,000 frames a second.");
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
            _unfilled.Clear();
        }

        if (_fillStarted)
        {
            _fill.Wait();
        }

        for (int index = 0; index < left.Length; index++)
        {
            left[index].FreeSamples(_memory);
        }
    }
}
