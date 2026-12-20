using System;
using System.Runtime.CompilerServices;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// Keeps the master output under its ceiling without clipping it: the mix is raised or lowered by the input gain, then a frame that
/// would go over takes the gain down at once, just enough to bring it to the ceiling; the gain holds a moment and comes back up over
/// the release. A loud mix is turned down, where clamping would flatten every peak into a crackle.
/// </summary>
internal sealed class Limiter
{
    /// <summary>The loudest sample there is, and the ceiling until another is set.</summary>
    public const float FullScale = 1;

    /// <summary>The seconds the gain holds after a peak, so the cycles of a loud tone all meet the same gain.</summary>
    public const float HoldSeconds = 0.03f;

    /// <summary>The seconds the gain takes to come most of the way back after the hold.</summary>
    public const float ReleaseSeconds = 0.12f;

    private const int HoldFrames = (int)(HoldSeconds * AudioFormat.SampleRate);

    /// <summary>A cut this small is none, so a mix the limiter let go of plays exactly as mixed.</summary>
    private const float NoCut = 1e-4f;

    /// <summary>What is left of a cut after a frame of release; the cut, not the gain, is decayed, which keeps it exact near unity.</summary>
    private static readonly float Keep = MathF.Exp(-1 / (ReleaseSeconds * AudioFormat.SampleRate));

    /// <summary>The gain the mix gets before it is limited, reached over the next block.</summary>
    public float InputGain = 1;

    /// <summary>The loudest sample let through, at most full scale.</summary>
    public float Ceiling = FullScale;

    private float _cut;
    private int _hold;
    private float _input = 1;

    /// <summary>Limits a block of interleaved stereo in place and returns the deepest cut in it: 0 when nothing was turned down.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float Process(Span<float> stereo)
    {
        int frames = stereo.Length / 2;
        if (_cut == 0 && _input == InputGain && TryPassUnder(stereo, frames))
        {
            return 0;
        }

        float cut = _cut;
        float deepest = cut;
        int hold = _hold;
        float ceiling = Math.Clamp(Ceiling, 0, FullScale);
        float input = _input;
        float step = 0;
        if (frames > 0)
        {
            step = (InputGain - input) / frames;
        }

        for (int index = 0; index + 1 < stereo.Length; index += 2)
        {
            input += step;
            if (hold > 0)
            {
                hold--;
            }
            else if (cut > 0)
            {
                cut *= Keep;
                if (cut < NoCut)
                {
                    cut = 0;
                }
            }

            float left = stereo[index] * input;
            float right = stereo[index + 1] * input;
            float sizeLeft = MathF.Abs(left);
            float sizeRight = MathF.Abs(right);
            float peak = MathF.Max(sizeLeft, sizeRight);
            float gain = 1 - cut;
            if (peak * gain > ceiling)
            {
                gain = ceiling / peak;
                cut = 1 - gain;
                hold = HoldFrames;
            }

            stereo[index] = left * gain;
            stereo[index + 1] = right * gain;
            deepest = MathF.Max(deepest, cut);
        }

        _cut = cut;
        _hold = hold;
        if (frames > 0)
        {
            _input = InputGain;
        }

        return deepest;
    }

    /// <summary>Lets go of any cut and takes the input gain at once, as before the first block.</summary>
    public void StartAgain()
    {
        _cut = 0;
        _hold = 0;
        _input = InputGain;
    }

    /// <summary>
    /// A block that stays under the ceiling at the input gain, with no cut held and the input gain not moving, only takes that gain:
    /// the loop over its frames would change nothing else. True when it was so.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool TryPassUnder(Span<float> stereo, int frames)
    {
        float ceiling = Math.Clamp(Ceiling, 0, FullScale);
        float input = _input;
        float loudest = MaxSize(stereo);
        if (loudest * input > ceiling)
        {
            return false;
        }

        if (input != 1)
        {
            Vector<float> gain = new Vector<float>(input);
            Span<Vector<float>> vectors = MemoryMarshal.Cast<float, Vector<float>>(stereo);
            for (int index = 0; index < vectors.Length; index++)
            {
                vectors[index] *= gain;
            }

            int whole = vectors.Length * Vector<float>.Count;
            for (int index = whole; index < stereo.Length; index++)
            {
                stereo[index] *= input;
            }
        }

        _hold = Math.Max(0, _hold - frames);
        return true;
    }

    /// <summary>The largest size of any sample, a vector at a time.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static float MaxSize(ReadOnlySpan<float> samples)
    {
        ReadOnlySpan<Vector<float>> vectors = MemoryMarshal.Cast<float, Vector<float>>(samples);
        Vector<float> loudest = Vector<float>.Zero;
        for (int index = 0; index < vectors.Length; index++)
        {
            Vector<float> size = Vector.Abs(vectors[index]);
            loudest = Vector.Max(loudest, size);
        }

        float largest = 0;
        for (int lane = 0; lane < Vector<float>.Count; lane++)
        {
            largest = MathF.Max(largest, loudest[lane]);
        }

        int whole = vectors.Length * Vector<float>.Count;
        for (int index = whole; index < samples.Length; index++)
        {
            float size = MathF.Abs(samples[index]);
            largest = MathF.Max(largest, size);
        }

        return largest;
    }
}
