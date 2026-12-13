using System;
using System.IO;

using NVorbis;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Decodes Ogg Vorbis files whole, through NVorbis, straight into the clip's memory; files of more than two channels keep their first two.</summary>
internal static class OggDecoder
{
    private const int ChunkFrames = 1024;

    public static SoundClip Decode(Stream file, ClipStore store)
    {
        VorbisReader reader = new VorbisReader(file, false);
        try
        {
            return DecodeAll(reader, store);
        }
        finally
        {
            reader.Dispose();
        }
    }

    private static SoundClip DecodeAll(VorbisReader reader, ClipStore store)
    {
        int channels = reader.Channels;
        int kept = Math.Min(channels, 2);
        long declared = reader.TotalSamples;
        int capacity = (int)Math.Max(declared, ChunkFrames);
        NativeBuffer<float> buffer = store.Allocate(capacity * kept);
        int frames = 0;
        Span<float> chunk = stackalloc float[ChunkFrames * channels];
        try
        {
            while (true)
            {
                int read = reader.ReadSamples(chunk);
                if (read <= 0)
                {
                    break;
                }

                int got = read / channels;
                if (frames + got > capacity)
                {
                    int grown = Math.Max(capacity * 2, frames + got);
                    buffer = Grow(store, buffer, frames * kept, grown * kept);
                    capacity = grown;
                }

                Span<float> samples = buffer.AsSpan();
                for (int frame = 0; frame < got; frame++)
                {
                    for (int channel = 0; channel < kept; channel++)
                    {
                        float sample = chunk[(frame * channels) + channel];
                        samples[((frames + frame) * kept) + channel] = Math.Clamp(sample, -1, 1);
                    }
                }

                frames += got;
            }
        }
        catch
        {
            store.Discard(ref buffer);
            throw;
        }

        if (frames < capacity)
        {
            buffer = Grow(store, buffer, frames * kept, frames * kept);
        }

        return store.Adopt(buffer, kept, reader.SampleRate);
    }

    /// <summary>Moves the first <paramref name="used"/> samples into room for <paramref name="samples"/> and gives the old room back.</summary>
    private static NativeBuffer<float> Grow(ClipStore store, NativeBuffer<float> buffer, int used, int samples)
    {
        NativeBuffer<float> grown = store.Allocate(samples);
        Span<float> from = buffer.AsSpan().Slice(0, used);
        Span<float> into = grown.AsSpan();
        from.CopyTo(into);
        store.Discard(ref buffer);
        return grown;
    }
}
