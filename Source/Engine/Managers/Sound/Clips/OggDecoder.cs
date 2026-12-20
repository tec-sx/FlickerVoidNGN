using System;
using System.IO;

using NVorbis;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Decodes Ogg Vorbis files whole, through NVorbis, straight into the clip's memory; files of more than two channels keep their first two.</summary>
internal static class OggDecoder
{
    /// <summary>The most channels a file may claim; more is a damaged header, and each takes room on the stack while decoding.</summary>
    public const int MaxChannels = 8;

    private const int ChunkFrames = 1024;

    // A Vorbis packet takes at least a byte and holds 4,096 frames at most, so no file holds more frames than this for each byte.
    private const long MostFramesPerByte = 4096;

    // What a file that says how long it is gets room for at first; music is about 3 frames a byte, and room grows as frames come.
    private const long LikelyFramesPerByte = 64;

    public static SoundClip Decode(Stream file, ClipStore store)
    {
        long fileBytes = long.MaxValue / MostFramesPerByte;
        if (file.CanSeek)
        {
            fileBytes = file.Length - file.Position;
        }

        VorbisReader reader;
        try
        {
            reader = new VorbisReader(file, false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidDataException("Not an Ogg Vorbis file that can be decoded: " + exception.Message, exception);
        }

        try
        {
            return DecodeAll(reader, store, fileBytes);
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidDataException("The Ogg Vorbis file is damaged: " + exception.Message, exception);
        }
        finally
        {
            reader.Dispose();
        }
    }

    /// <summary>Why a file that claims these channels and frames in that many bytes is not decoded, or null when it can be.</summary>
    public static string? Check(int channels, long frames, long fileBytes)
    {
        if (channels < 1 || channels > MaxChannels)
        {
            return "The Ogg Vorbis file claims " + channels + " channels; 1 to " + MaxChannels + " are read.";
        }

        if (frames < 0 || frames > fileBytes * MostFramesPerByte || frames > int.MaxValue / 2)
        {
            return "The Ogg Vorbis file claims " + frames + " frames, more than its " + fileBytes + " bytes hold.";
        }

        return null;
    }

    private static SoundClip DecodeAll(VorbisReader reader, ClipStore store, long fileBytes)
    {
        int channels = reader.Channels;
        long declared = reader.TotalSamples;
        string? problem = Check(channels, declared, fileBytes);
        if (problem != null)
        {
            throw new InvalidDataException(problem);
        }

        int kept = Math.Min(channels, 2);
        long likely = Math.Min(declared, fileBytes * LikelyFramesPerByte);
        int capacity = (int)Math.Max(likely, ChunkFrames);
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
                        samples[((frames + frame) * kept) + channel] = DecodedSample.Hold(sample);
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
