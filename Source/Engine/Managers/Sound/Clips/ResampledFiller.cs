using System;
using System.IO;

using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>Brings samples of another rate to the mixer's a step at a time, decoding them first where a filler of their own makes them.</summary>
internal sealed class ResampledFiller : ClipFiller
{
    private const int StepFrames = 1024;

    private readonly MemoryManager _memory;
    private readonly Resampler _resampler;
    private readonly ClipFiller? _decoder;
    private readonly int _sourceFrames;
    private NativeBuffer<float> _source;
    private int _sourceReady;

    /// <summary>Owns <paramref name="source"/> and the decoder that fills it; without a decoder it is whole already.</summary>
    public ResampledFiller(Resampler resampler, NativeBuffer<float> source, ClipFiller? decoder, MemoryManager memory)
    {
        _resampler = resampler;
        _source = source;
        _sourceFrames = source.Length / resampler.Channels;
        _decoder = decoder;
        _memory = memory;
        if (decoder == null)
        {
            _sourceReady = _sourceFrames;
        }
    }

    public override int Fill(Span<float> samples, int ready)
    {
        int channels = _resampler.Channels;
        int count = Math.Min(StepFrames, (samples.Length / channels) - ready);
        Span<float> source = _source.AsSpan();
        int needed = _resampler.GetReach(ready + count - 1);
        needed = Math.Min(needed, _sourceFrames);
        while (_sourceReady < needed)
        {
            int decoded = _decoder!.Fill(source, _sourceReady);
            if (decoded <= 0)
            {
                throw new InvalidDataException("The samples end at frame " + _sourceReady + " of " + _sourceFrames + ".");
            }

            _sourceReady += decoded;
        }

        Span<float> into = samples.Slice(ready * channels, count * channels);
        _resampler.Resample(source, ready, into);
        return count;
    }

    public override void Dispose()
    {
        if (_decoder != null)
        {
            _decoder.Dispose();
        }

        _memory.Free(ref _source);
    }
}
