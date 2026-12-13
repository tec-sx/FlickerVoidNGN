using System;
using System.IO;

using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Reads <c>.wav</c> and <c>.ogg</c> files for the Resource Manager; the decoded samples go into memory the collector never sees.</summary>
internal sealed class SoundClipLoader : IResourceLoader<SoundClip>
{
    private readonly ClipStore _store;
    private readonly MemoryManager _memory;

    public SoundClipLoader(ClipStore store, MemoryManager memory)
    {
        _store = store;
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
        if (path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
        {
            return LoadWav(file);
        }

        return OggDecoder.Decode(file, _store);
    }

    public void Save(SoundClip resource, Stream file)
    {
        throw new NotSupportedException("Sound clips are read, never written.");
    }

    /// <summary>Reads the whole file into native memory, decodes it and gives the bytes back.</summary>
    private SoundClip LoadWav(Stream file)
    {
        if (!file.CanSeek)
        {
            MemoryStream copy = new MemoryStream();
            file.CopyTo(copy);
            copy.Position = 0;
            file = copy;
        }

        int length = (int)(file.Length - file.Position);
        NativeBuffer<byte> bytes = _memory.AllocateUncleared<byte>(length, MemoryTagType.Sound);
        try
        {
            Span<byte> into = bytes.AsSpan();
            int done = 0;
            while (done < length)
            {
                Span<byte> rest = into.Slice(done);
                int read = file.Read(rest);
                if (read <= 0)
                {
                    break;
                }

                done += read;
            }

            ReadOnlySpan<byte> whole = into.Slice(0, done);
            return WavDecoder.Decode(whole, _store);
        }
        finally
        {
            _memory.Free(ref bytes);
        }
    }
}
