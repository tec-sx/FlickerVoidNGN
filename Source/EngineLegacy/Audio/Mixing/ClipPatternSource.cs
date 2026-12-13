namespace FlickerVoid.EngineLegacy.Audio.Mixing;

/// <summary>
/// Plays a clip on a <see cref="ClipPattern"/>: silent outside its stretch of the region, its file starting over every period
/// within it, and the region starting over when it ends, so a clip of a looping cue plays every pass on the same frames. Where the
/// region cuts the file (a stretch ending inside it, or starting part way into it) it fades over a few frames, so nothing clicks;
/// a clip filling a region its file divides goes on across the region's end unbroken.
/// </summary>
public sealed class ClipPatternSource : ISoundSource
{
    private readonly SoundClip _clip;
    private readonly ClipPattern _pattern;
    private readonly double _rate;
    private readonly int _declick;
    private readonly bool _fadesOut;
    private readonly bool _fadesIn;
    private double _position;

    public ClipPatternSource(SoundClip clip, ClipPattern pattern, int declickFrames)
    {
        if (pattern.Period < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pattern), pattern.Period, "A clip's period is at least a frame.");
        }

        _clip = clip;
        _pattern = pattern;
        _rate = clip.SampleRate / (double)AudioFormat.SampleRate;
        _declick = Math.Max(1, declickFrames);
        _position = pattern.Start;
        bool continuous = pattern.Length > 0 && pattern.From <= 0.5 && pattern.To >= pattern.Length - 0.5 && IsWhole(pattern.Length / pattern.Period);
        _fadesOut = !continuous;
        _fadesIn = !continuous && !IsWhole(pattern.Offset / pattern.Period);
    }

    public int Read(Span<float> stereo)
    {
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
                double at = local * _rate;
                int index = (int)at;
                if (index < _clip.Frames && gain > 0)
                {
                    float blend = (float)(at - index);
                    int next = Math.Min(index + 1, _clip.Frames - 1);
                    left = Sample(index, 0, next, blend) * gain;
                    right = _clip.Channels == 1 ? left : Sample(index, 1, next, blend) * gain;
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

    private static bool IsWhole(double value) => Math.Abs(value - Math.Round(value)) < 0.0001;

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

    private float Sample(int index, int channel, int next, float blend)
    {
        float[] samples = _clip.Samples;
        float here = samples[(index * _clip.Channels) + channel];
        float there = samples[(next * _clip.Channels) + channel];
        return here + ((there - here) * blend);
    }
}
