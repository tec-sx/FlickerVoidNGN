using System;

using Straylight.Engine.Managers.Sound.Clips;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Decoded sound in memory the collector never sees, one or two channels interleaved, which the mixer reads itself. A <c>.wav</c> or
/// <c>.ogg</c> file's clip comes from the Resource Manager (<c>Resources.Load&lt;SoundClip&gt;</c>), one made of samples from
/// <see cref="SoundManager.CreateClip"/>. Every clip is kept at the mixer's rate: one made at another is brought to it once, as it is
/// made. Disposing it while voices play it frees it once the last of them has ended, and has the
/// Resource Manager forget its file at once. The Sound Manager disposes a clip whose file changed, so ask the Resource Manager for
/// it again, and frees every clip left when it is disposed.
/// </summary>
public sealed class SoundClip : IDisposable
{
    public readonly int Channels;
    public readonly int Frames;

    private readonly ClipStore _store;
    private NativeBuffer<float> _samples;
    private string? _path;
    private int _voices;
    private bool _disposed;

    internal SoundClip(ClipStore store, NativeBuffer<float> samples, int channels)
    {
        _store = store;
        _samples = samples;
        Channels = channels;
        Frames = samples.Length / channels;
    }

    /// <summary>The samples, interleaved by channel; empty once freed.</summary>
    public NativeBuffer<float> Samples => _samples;

    public double Seconds
    {
        get
        {
            return Frames / (double)AudioFormat.SampleRate;
        }
    }

    /// <summary>Whether it was disposed; its samples may still be playing out.</summary>
    public bool IsDisposed => _disposed;

    /// <summary>The file it was read from, or null for one made in code.</summary>
    internal string? Path => _path;

    /// <summary>The voices playing it now, as the main thread counts them.</summary>
    internal int Voices => _voices;

    /// <summary>Frees the samples now, or once the last voice playing them has ended (at the Update that tells of it).</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_voices == 0)
        {
            _store.Free(this);
        }

        if (_path != null)
        {
            _store.Forget(_path, this);
        }
    }

    /// <summary>Names the file it was read from, as its loader does.</summary>
    internal void ReadFrom(string path)
    {
        _path = path;
    }

    internal void AddVoice()
    {
        _voices++;
    }

    internal void RemoveVoice()
    {
        _voices--;
        if (_voices == 0 && _disposed)
        {
            _store.Free(this);
        }
    }

    internal void FreeSamples(MemoryManager memory)
    {
        _disposed = true;
        memory.Free(ref _samples);
    }
}
