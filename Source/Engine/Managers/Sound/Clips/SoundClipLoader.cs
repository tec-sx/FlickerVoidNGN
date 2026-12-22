using System;
using System.IO;

using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Reads <c>.wav</c> and <c>.ogg</c> files for the Resource Manager; the decoded samples go into memory the collector never sees.</summary>
internal sealed class SoundClipLoader : IResourceLoader<SoundClip>
{
    private readonly ClipStore _store;
    private readonly ResourceManager _resources;
    private readonly MemoryManager _memory;

    public SoundClipLoader(ClipStore store, ResourceManager resources, MemoryManager memory)
    {
        _store = store;
        _resources = resources;
        _memory = memory;
    }

    public bool CanSave
    {
        get
        {
            return false;
        }
    }

    public SoundClip Load(Stream file, string path)
    {
        SoundClip clip;
        if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            clip = LoadWav(file, path);
        }
        else
        {
            clip = LoadOgg(file, path);
        }

        clip.ReadFrom(path);
        return clip;
    }

    public void Save(SoundClip resource, Stream file)
    {
        throw new NotSupportedException("Sound clips are read, never written.");
    }

    /// <summary>Reads the whole file into native memory, where the clip's filler decodes it from in the background.</summary>
    private SoundClip LoadOgg(Stream file, string path)
    {
        NativeBuffer<byte> bytes = _resources.ReadNative(file, path, MemoryTagType.Sound);
        OggFiller decoder;
        try
        {
            decoder = new OggFiller(bytes, _memory);
        }
        catch (Exception exception)
        {
            _memory.Free(ref bytes);
            if (exception is OutOfMemoryException || exception is InvalidDataException)
            {
                throw;
            }

            throw new InvalidDataException("Not an Ogg Vorbis file that can be decoded: " + exception.Message, exception);
        }

        return _store.Create(decoder, decoder.Channels, decoder.SampleRate, decoder.Frames);
    }

    /// <summary>Reads the whole file into native memory, decodes it and gives the bytes back.</summary>
    private SoundClip LoadWav(Stream file, string path)
    {
        NativeBuffer<byte> bytes = _resources.ReadNative(file, path, MemoryTagType.Sound);
        try
        {
            ReadOnlySpan<byte> whole = bytes.AsSpan();
            return WavDecoder.Decode(whole, _store);
        }
        finally
        {
            _memory.Free(ref bytes);
        }
    }
}
