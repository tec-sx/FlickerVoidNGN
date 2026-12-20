using System;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// A room's reverberation in the Freeverb design (Jezar, public domain): eight low-passed feedback combs and four all-pass filters
/// for each ear, the right ear's delays a little longer so the two differ. The 24 delay lines lie end to end in one array, and each
/// line runs through a whole block before the next, so a line's samples stay in the cache while it works.
/// </summary>
internal sealed class Reverb
{
    private const int Combs = 8;
    private const int AllPasses = 4;
    private const int StereoSpread = 23;
    private const float FixedGain = 0.015f;
    private const float AllPassFeedback = 0.5f;

    /// <summary>
    /// Added to every input sample, so a tail dying away settles at this tiny level (some 300 dB down) instead of sinking into the
    /// subnormal numbers, which the processor works on many times slower: measured, a dying tail cost 50 µs a block instead of 7.
    /// </summary>
    private const float AntiDenormal = 1e-18f;

    /// <summary>The comb delays at 44.1 kHz, left ear: lines 0 to 7, right ear 8 to 15.</summary>
    private static readonly int[] CombTunings = new int[] { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };

    /// <summary>The all-pass delays at 44.1 kHz, left ear: lines 16 to 19, right ear 20 to 23.</summary>
    private static readonly int[] AllPassTunings = new int[] { 556, 441, 341, 225 };

    private readonly float[] _lines;
    private readonly int[] _start = new int[(Combs + AllPasses) * 2];
    private readonly int[] _length = new int[(Combs + AllPasses) * 2];
    private readonly int[] _index = new int[(Combs + AllPasses) * 2];
    private readonly float[] _store = new float[Combs * 2];
    private readonly float[] _mono = new float[AudioFormat.BlockFrames];
    private readonly float[] _left = new float[AudioFormat.BlockFrames];
    private readonly float[] _right = new float[AudioFormat.BlockFrames];
    private float _feedback = 0.84f;
    private float _damp = 0.2f;

    public Reverb()
    {
        double scale = AudioFormat.SampleRate / 44100.0;
        int total = 0;
        for (int ear = 0; ear < 2; ear++)
        {
            int spread = ear * StereoSpread;
            for (int comb = 0; comb < Combs; comb++)
            {
                int line = (ear * Combs) + comb;
                total = Place(line, (int)((CombTunings[comb] + spread) * scale), total);
            }

            for (int pass = 0; pass < AllPasses; pass++)
            {
                int line = (Combs * 2) + (ear * AllPasses) + pass;
                total = Place(line, (int)((AllPassTunings[pass] + spread) * scale), total);
            }
        }

        _lines = new float[total];
    }

    /// <summary>How big the room is, from 0 (a closet, a short tail) to 1 (a hall, seconds of tail).</summary>
    public float Size
    {
        get
        {
            return (_feedback - 0.7f) / 0.28f;
        }

        set
        {
            _feedback = (Math.Clamp(value, 0, 1) * 0.28f) + 0.7f;
        }
    }

    /// <summary>How much the walls soak up high sounds, from 0 (bright) to 1 (dull).</summary>
    public float Damping
    {
        get
        {
            return _damp / 0.9f;
        }

        set
        {
            _damp = Math.Clamp(value, 0, 1) * 0.9f;
        }
    }

    /// <summary>Adds the room's response to the interleaved stereo <paramref name="input"/> into <paramref name="output"/>, at <paramref name="wet"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Process(ReadOnlySpan<float> input, Span<float> output, float wet)
    {
        int frames = input.Length / AudioFormat.Channels;
        Span<float> mono = _mono.AsSpan(0, frames);
        Span<float> left = _left.AsSpan(0, frames);
        Span<float> right = _right.AsSpan(0, frames);
        for (int frame = 0; frame < frames; frame++)
        {
            mono[frame] = ((input[frame * 2] + input[(frame * 2) + 1]) * FixedGain) + AntiDenormal;
        }

        left.Clear();
        right.Clear();
        for (int comb = 0; comb < Combs; comb++)
        {
            RunComb(comb, mono, left);
            RunComb(Combs + comb, mono, right);
        }

        for (int pass = 0; pass < AllPasses; pass++)
        {
            RunAllPass((Combs * 2) + pass, left);
            RunAllPass((Combs * 2) + AllPasses + pass, right);
        }

        float gain = wet * 3;
        for (int frame = 0; frame < frames; frame++)
        {
            output[frame * 2] += left[frame] * gain;
            output[(frame * 2) + 1] += right[frame] * gain;
        }
    }

    /// <summary>Forgets everything heard so far: the room is silent again.</summary>
    public void Clear()
    {
        Array.Clear(_lines);
        Array.Clear(_store);
    }

    private int Place(int line, int length, int start)
    {
        int kept = Math.Max(1, length);
        _start[line] = start;
        _length[line] = kept;
        return start + kept;
    }

    /// <summary>A low-passed feedback comb over the block, its output added to <paramref name="output"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void RunComb(int line, ReadOnlySpan<float> input, Span<float> output)
    {
        int length = _length[line];
        Span<float> delay = _lines.AsSpan(_start[line], length);
        int index = _index[line];
        float store = _store[line];
        float feedback = _feedback;
        float damp = _damp;
        float keep = 1 - damp;
        for (int frame = 0; frame < input.Length; frame++)
        {
            float delayed = delay[index];
            store = (delayed * keep) + (store * damp);
            delay[index] = input[frame] + (store * feedback);
            index++;
            if (index >= length)
            {
                index = 0;
            }

            output[frame] += delayed;
        }

        _index[line] = index;
        _store[line] = store;
    }

    /// <summary>An all-pass filter over the block, in place.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void RunAllPass(int line, Span<float> signal)
    {
        int length = _length[line];
        Span<float> delay = _lines.AsSpan(_start[line], length);
        int index = _index[line];
        for (int frame = 0; frame < signal.Length; frame++)
        {
            float buffered = delay[index];
            float input = signal[frame];
            delay[index] = input + (buffered * AllPassFeedback);
            index++;
            if (index >= length)
            {
                index = 0;
            }

            signal[frame] = buffered - input;
        }

        _index[line] = index;
    }
}
