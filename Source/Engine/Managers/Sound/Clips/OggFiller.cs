using System;
using System.IO;

using NVorbis;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Decodes an Ogg Vorbis file a step at a time, through NVorbis, straight into the clip's memory; a file of more than two channels keeps its first two.</summary>
internal sealed class OggFiller : ClipFiller
{
    /// <summary>The most channels a file may claim; more is a damaged header, and each takes room on the stack while decoding.</summary>
    public const int MaxChannels = 8;

    private const int StepFrames = 1024;

    // A Vorbis packet takes at least a byte and holds 4,096 frames at most, so no file holds more frames than this for each byte.
    private const long MostFramesPerByte = 4096;

    public readonly int Channels;
    public readonly int SampleRate;
    public readonly int Frames;

    private readonly MemoryManager _memory;
    private readonly VorbisReader _reader;
    private readonly int _fileChannels;
    private NativeBuffer<byte> _file;

    /// <summary>Reads the headers and owns the file's bytes from then on; a file that can't be decoded throws, and its bytes stay the caller's.</summary>
    public unsafe OggFiller(NativeBuffer<byte> file, MemoryManager memory)
    {
        _memory = memory;
        UnmanagedMemoryStream stream = new UnmanagedMemoryStream(file.Pointer, file.Length);
        _reader = new VorbisReader(stream, true);
        _fileChannels = _reader.Channels;
        SampleRate = _reader.SampleRate;
        long frames = _reader.TotalSamples;
        string? problem = Check(_fileChannels, SampleRate, frames, file.Length);
        if (problem != null)
        {
            throw new InvalidDataException(problem);
        }

        Channels = Math.Min(_fileChannels, 2);
        Frames = (int)frames;
        _file = file;
    }

    /// <summary>Why a file that claims these channels, this rate and these frames in that many bytes is not decoded, or null when it can be.</summary>
    public static string? Check(int channels, int sampleRate, long frames, long fileBytes)
    {
        if (channels < 1 || channels > MaxChannels)
        {
            return "The Ogg Vorbis file claims " + channels + " channels; 1 to " + MaxChannels + " are read.";
        }

        if (!Resampler.IsRate(sampleRate))
        {
            return "The Ogg Vorbis file claims " + sampleRate + " frames a second; " + Resampler.MinRate + " to " + Resampler.MaxRate + " are read.";
        }

        if (frames < 0 || frames > fileBytes * MostFramesPerByte || frames > int.MaxValue / 2)
        {
            return "The Ogg Vorbis file claims " + frames + " frames, more than its " + fileBytes + " bytes hold.";
        }

        return null;
    }

    public override int Fill(Span<float> samples, int ready)
    {
        int frames = Math.Min(StepFrames, (samples.Length / Channels) - ready);
        Span<float> decoded = stackalloc float[StepFrames * _fileChannels];
        Span<float> wanted = decoded.Slice(0, frames * _fileChannels);
        int read = _reader.ReadSamples(wanted);
        int got = read / _fileChannels;
        if (got <= 0)
        {
            throw new InvalidDataException("The Ogg Vorbis file ends at frame " + ready + " of the " + Frames + " it claims.");
        }

        Span<float> into = samples.Slice(ready * Channels, got * Channels);
        for (int frame = 0; frame < got; frame++)
        {
            for (int channel = 0; channel < Channels; channel++)
            {
                float sample = wanted[(frame * _fileChannels) + channel];
                into[(frame * Channels) + channel] = DecodedSample.Hold(sample);
            }
        }

        return got;
    }

    public override void Dispose()
    {
        _reader.Dispose();
        _memory.Free(ref _file);
    }
}
