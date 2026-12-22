using System;
using System.Threading;

using Straylight.Engine.Managers.Sound.Clips;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// Decoded sound in memory the collector never sees, one or two channels interleaved, which the mixer reads itself. A <c>.wav</c> or
/// <c>.ogg</c> file's clip comes from the Resource Manager (<c>Resources.Load&lt;SoundClip&gt;</c>), one made of samples from
/// <see cref="SoundManager.CreateClip(ReadOnlySpan{float}, int, int)"/>. Every clip is kept at the mixer's rate. The samples of an
/// <c>.ogg</c>, of a file at another rate and of a <see cref="ClipFiller"/> are made in the background while the clip may play
/// already: playing it makes the first ones at once, and what is not made yet is silent. Disposing it while voices play it frees it once the last of them has ended, and has the
/// Resource Manager forget its file at once. The Sound Manager disposes a clip whose file changed, so ask the Resource Manager for
/// it again, and frees every clip left when it is disposed.
/// </summary>
public sealed class SoundClip : IDisposable
{
    public readonly int Channels;
    public readonly int Frames;

    // The frames made at once where a voice starts, about five frames of a game at 60 a second: the background is ahead by then.
    private const int HeadStart = 4096;

    private readonly ClipStore _store;
    private readonly Lock _fillLock = new Lock();
    private NativeBuffer<float> _samples;
    private ClipFiller? _filler;
    private string? _path;
    private int _ready;
    private int _voices;
    private bool _disposed;

    internal SoundClip(ClipStore store, NativeBuffer<float> samples, int channels, ClipFiller? filler)
    {
        _store = store;
        _samples = samples;
        _filler = filler;
        Channels = channels;
        Frames = samples.Length / channels;
        if (filler == null || Frames == 0)
        {
            EndFilling();
        }
    }

    /// <summary>All the samples, interleaved by channel, making those that are missing first, so never ask on the sound thread; empty once freed.</summary>
    public NativeBuffer<float> Samples
    {
        get
        {
            FillTo(Frames);
            return _samples;
        }
    }

    /// <summary>The samples as they are now, silent where they are not made yet, as the sound thread reads them; empty once freed.</summary>
    public NativeBuffer<float> SamplesSoFar => _samples;

    /// <summary>Whether every sample is made.</summary>
    public bool IsReady
    {
        get
        {
            return Volatile.Read(ref _ready) == Frames;
        }
    }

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

    /// <summary>Makes the samples a voice that starts at a frame needs until the background is ahead of it, as whoever plays it from there asks for beforehand.</summary>
    public void PrepareFrom(int frame)
    {
        long wanted = Math.Min((long)frame + HeadStart, Frames);
        FillTo((int)wanted);
    }

    /// <summary>Copies the frames from <paramref name="frame"/> on, made first where they are missing, and returns how many: fewer than there is room for at the clip's end, and 0 once it is freed.</summary>
    public int Read(int frame, Span<float> into)
    {
        int count = Math.Min(into.Length / Channels, Frames - frame);
        if (count <= 0)
        {
            return 0;
        }

        FillTo(frame + count);
        lock (_fillLock)
        {
            if (_samples.IsEmpty)
            {
                return 0;
            }

            Span<float> samples = _samples.AsSpan().Slice(frame * Channels, count * Channels);
            samples.CopyTo(into);
            return count;
        }
    }

    /// <summary>Makes the next samples; a filler that fails leaves the rest silent.</summary>
    internal void FillStep()
    {
        lock (_fillLock)
        {
            if (_filler == null)
            {
                return;
            }

            int filled = 0;
            try
            {
                Span<float> samples = _samples.AsSpan();
                filled = _filler.Fill(samples, _ready);
            }
            catch (Exception exception)
            {
                _store.TellFailed(this, _ready, exception);
            }

            if (filled <= 0 || _ready + filled >= Frames)
            {
                EndFilling();
                return;
            }

            Volatile.Write(ref _ready, _ready + filled);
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
        lock (_fillLock)
        {
            EndFilling();
            memory.Free(ref _samples);
        }
    }

    private void FillTo(int frames)
    {
        while (Volatile.Read(ref _ready) < frames)
        {
            FillStep();
        }
    }

    private void EndFilling()
    {
        if (_filler != null)
        {
            _filler.Dispose();
            _filler = null;
        }

        Volatile.Write(ref _ready, Frames);
    }
}
