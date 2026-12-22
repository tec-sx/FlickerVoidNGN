using System;
using Straylight.Engine.Managers.Sound;

namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>
/// Plays a clip on a <see cref="ClipPattern"/>: silent outside its stretch of the region, its file starting over every period
/// within it, and the region starting over when it ends, so a clip of a looping cue plays every pass on the same frames. Where the
/// region cuts the file (a stretch ending inside it, or starting part way into it) it fades over a few frames, so nothing clicks;
/// a clip filling a region its file divides goes on across the region's end unbroken. Whatever plays on a grid (the Music
/// extension does) keeps these and sets them again for each voice, once the voice before has ended.
/// </summary>
public sealed class ClipPatternSource : ISoundSource
{
    private SoundClip? _clip;
    private ClipPattern _pattern;
    private int _declick;
    private bool _fadesOut;
    private bool _fadesIn;
    private double _position;

    public ClipPatternSource()
    {
    }

    public ClipPatternSource(SoundClip clip, in ClipPattern pattern, int declickFrames)
    {
        Set(clip, in pattern, declickFrames);
    }

    public SoundClip? Clip => _clip;

    /// <summary>Plays another clip from the start of its pattern, where its samples are made at once if they are not yet.</summary>
    public void Set(SoundClip clip, in ClipPattern pattern, int declickFrames)
    {
        if (pattern.Period < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pattern), pattern.Period, "A clip's period is at least a frame.");
        }

        _clip = clip;
        _pattern = pattern;
        _declick = Math.Max(1, declickFrames);
        _position = pattern.Start;
        bool continuous = pattern.Length > 0 && pattern.From <= 0.5 && pattern.To >= pattern.Length - 0.5 && IsWhole(pattern.Length / pattern.Period);
        _fadesOut = !continuous;
        _fadesIn = !continuous && !IsWhole(pattern.Offset / pattern.Period);
        double into = Math.Max(pattern.Start - pattern.From, 0);
        double first = (pattern.Offset + into) % pattern.Period;
        clip.PrepareFrom((int)Math.Clamp(first, 0, clip.Frames));
    }

    public int Read(Span<float> stereo)
    {
        SoundClip clip = _clip!;
        ReadOnlySpan<float> samples = clip.SamplesSoFar.AsSpan();
        int channels = clip.Channels;
        int last = clip.Frames - 1;
        int frames = stereo.Length / AudioFormat.Channels;
        for (int frame = 0; frame < frames; frame++)
        {
            float left = 0;
            float right = 0;
            double position = _position;
            if (position >= _pattern.From && position < _pattern.To)
            {
                float gain = Envelope(position);
                double local = (_pattern.Offset + position - _pattern.From) % _pattern.Period;
                int index = (int)local;
                if (index < clip.Frames && gain > 0)
                {
                    float blend = (float)(local - index);
                    int next = Math.Min(index + 1, last);
                    left = Sample(samples, channels, index, 0, next, blend) * gain;
                    right = left;
                    if (channels > 1)
                    {
                        right = Sample(samples, channels, index, 1, next, blend) * gain;
                    }
                }
            }

            stereo[frame * 2] = left;
            stereo[(frame * 2) + 1] = right;
            _position++;
            if (_pattern.Length > 0 && _position >= _pattern.Length)
            {
                _position -= _pattern.Length;
            }
        }

        return frames;
    }

    /// <summary>Moves on as if the frames had played, by a sum: a pattern is the same every pass of its region.</summary>
    public long Skip(long frames)
    {
        double position = _position + frames;
        if (_pattern.Length > 0)
        {
            position %= _pattern.Length;
        }

        _position = position;
        return frames;
    }

    private static bool IsWhole(double value)
    {
        return Math.Abs(value - Math.Round(value)) < 0.0001;
    }

    private static float Sample(ReadOnlySpan<float> samples, int channels, int index, int channel, int next, float blend)
    {
        float here = samples[(index * channels) + channel];
        float there = samples[(next * channels) + channel];
        return here + ((there - here) * blend);
    }

    private float Envelope(double position)
    {
        float gain = 1;
        if (_fadesOut)
        {
            double left = _pattern.To - position;
            if (left < _declick)
            {
                gain *= (float)(left / _declick);
            }
        }

        if (_fadesIn)
        {
            double into = position - _pattern.From;
            if (into < _declick)
            {
                gain *= (float)(into / _declick);
            }
        }

        return gain;
    }
}
