using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Decodes WAV files: PCM of 8, 16, 24 or 32 bits and 32-bit floats, mono or stereo (the first two channels of more).</summary>
internal static class WavDecoder
{
    private const ushort Pcm = 1;
    private const ushort Float = 3;
    private const ushort Extensible = 0xFFFE;

    public static SoundClip Decode(ReadOnlySpan<byte> file, ClipStore store)
    {
        if (file.Length < 12 || !file.Slice(0, 4).SequenceEqual("RIFF"u8) || !file.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("Not a WAV file.");
        }

        ushort format = 0;
        int channels = 0;
        int sampleRate = 0;
        int bits = 0;
        int position = 12;
        while (position + 8 <= file.Length)
        {
            ReadOnlySpan<byte> id = file.Slice(position, 4);
            ReadOnlySpan<byte> sizeBytes = file.Slice(position + 4, 4);
            uint declared = BinaryPrimitives.ReadUInt32LittleEndian(sizeBytes);
            int start = position + 8;
            long left = file.Length - start;
            int size = (int)Math.Min(declared, left);
            ReadOnlySpan<byte> chunk = file.Slice(start, size);
            if (id.SequenceEqual("fmt "u8) && size >= 16)
            {
                ReadOnlySpan<byte> channelBytes = chunk.Slice(2);
                ReadOnlySpan<byte> rateBytes = chunk.Slice(4);
                ReadOnlySpan<byte> bitBytes = chunk.Slice(14);
                format = BinaryPrimitives.ReadUInt16LittleEndian(chunk);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(channelBytes);
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(rateBytes);
                bits = BinaryPrimitives.ReadUInt16LittleEndian(bitBytes);
                if (format == Extensible && size >= 26)
                {
                    ReadOnlySpan<byte> subFormat = chunk.Slice(24);
                    format = BinaryPrimitives.ReadUInt16LittleEndian(subFormat);
                }
            }
            else if (id.SequenceEqual("data"u8))
            {
                return DecodeData(chunk, format, channels, sampleRate, bits, store);
            }

            position = start + size + (size & 1);
        }

        throw new InvalidDataException("The WAV file has no data.");
    }

    private static SoundClip DecodeData(ReadOnlySpan<byte> data, ushort format, int channels, int sampleRate, int bits, ClipStore store)
    {
        bool knownPcm = format == Pcm && (bits == 8 || bits == 16 || bits == 24 || bits == 32);
        bool knownFloat = format == Float && bits == 32;
        if ((!knownPcm && !knownFloat) || channels < 1 || !Resampler.IsRate(sampleRate))
        {
            string problem = string.Format(CultureInfo.InvariantCulture, "Unsupported WAV format: format {0}, {1} bits, {2} channels, {3} frames a second.", format, bits, channels, sampleRate);
            throw new InvalidDataException(problem);
        }

        int bytes = bits / 8;
        int frames = data.Length / (bytes * channels);
        int kept = Math.Min(channels, 2);
        NativeBuffer<float> buffer = store.Allocate(frames * kept);
        Span<float> samples = buffer.AsSpan();
        for (int frame = 0; frame < frames; frame++)
        {
            for (int channel = 0; channel < kept; channel++)
            {
                int offset = ((frame * channels) + channel) * bytes;
                ReadOnlySpan<byte> sample = data.Slice(offset, bytes);
                samples[(frame * kept) + channel] = ReadSample(sample, format, bits);
            }
        }

        return store.Adopt(buffer, kept, sampleRate);
    }

    private static float ReadSample(ReadOnlySpan<byte> sample, ushort format, int bits)
    {
        if (format == Float)
        {
            float value = BinaryPrimitives.ReadSingleLittleEndian(sample);
            return DecodedSample.Hold(value);
        }

        switch (bits)
        {
            case 8:
                return (sample[0] - 128) / 128f;
            case 16:
                return BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768f;
            case 24:
                int whole = sample[0] | (sample[1] << 8) | ((sbyte)sample[2] << 16);
                return whole / 8388608f;
            default:
                return BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648f;
        }
    }
}
