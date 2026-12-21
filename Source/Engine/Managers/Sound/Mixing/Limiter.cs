using System;
using System.Runtime.CompilerServices;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// Keeps the master output under its ceiling without clipping it: the mix is raised or lowered by the input gain, then a frame that
/// would go over takes the gain down just enough to bring it to the ceiling; the gain holds a moment and comes back up over the
/// release. A loud mix is turned down, where clamping would flatten every peak into a crackle. Reading ahead, it gives the mix 1.5 ms
/// late and takes the gain down in even steps over that time, so the gain is there as the peak arrives; without, the gain drops within
/// the peak's own sample, which cuts the first rise flat.
/// </summary>
internal sealed class Limiter
{
    /// <summary>The loudest sample there is, and the ceiling until another is set.</summary>
    public const float FullScale = 1;

    /// <summary>The seconds the gain holds after a peak, so the cycles of a loud tone all meet the same gain.</summary>
    public const float HoldSeconds = 0.03f;

    /// <summary>The seconds the gain takes to come most of the way back after the hold.</summary>
    public const float ReleaseSeconds = 0.12f;

    /// <summary>The frames the mix is read ahead and given late: 1.5 ms.</summary>
    public const int AheadFrames = 72;

    private const int HoldFrames = (int)(HoldSeconds * AudioFormat.SampleRate);

    /// <summary>A cut this small is none, so a mix the limiter let go of plays exactly as mixed.</summary>
    private const float NoCut = 1e-4f;

    /// <summary>What is left of a cut after a frame of release; the cut, not the gain, is decayed, which keeps it exact near unity.</summary>
    private static readonly float Keep = MathF.Exp(-1 / (ReleaseSeconds * AudioFormat.SampleRate));

    /// <summary>The gain the mix gets before it is limited, reached over the next block.</summary>
    public float InputGain = 1;

    /// <summary>The loudest sample let through, at most full scale.</summary>
    public float Ceiling = FullScale;

    // The frames held back, each with the cut it asked for as it came, in a ring; empty without reading ahead.
    private readonly float[] _held;
    private readonly float[] _heldCut;
    private int _at;
    private float _cut;
    private float _applied;
    private float _slope;
    private int _hold;
    private float _input = 1;

    public Limiter(bool readsAhead)
    {
        int ahead = 0;
        if (readsAhead)
        {
            ahead = AheadFrames;
        }

        _held = new float[ahead * 2];
        _heldCut = new float[ahead];
    }

    /// <summary>Limits a block of interleaved stereo in place and returns the deepest cut in it: 0 when nothing was turned down.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public float Process(Span<float> stereo)
    {
        int frames = stereo.Length / 2;
        if (_cut == 0 && _applied == 0 && _input == InputGain && TryPassUnder(stereo, frames))
        {
            return 0;
        }

        float[] held = _held;
        float[] heldCut = _heldCut;
        int ahead = heldCut.Length;
        int at = _at;
        float cut = _cut;
        float applied = _applied;
        float slope = _slope;
        float deepest = applied;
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
            if (peak * (1 - cut) > ceiling)
            {
                cut = 1 - (ceiling / peak);
                hold = HoldFrames;
            }

            if (ahead == 0)
            {
                applied = cut;
            }
            else
            {
                // The frame that came this long ago goes out now, under its own cut at the least; a deeper cut asked for since
                // is come down to in even steps, sized to be there as the frame that asked goes out.
                float early = 0;
                if (cut > applied)
                {
                    float needed = (cut - applied) / ahead;
                    slope = MathF.Max(slope, needed);
                    early = MathF.Min(cut, applied + slope);
                }
                else
                {
                    slope = 0;
                }

                applied = MathF.Max(heldCut[at], early);
                heldCut[at] = cut;
                float late = held[at * 2];
                held[at * 2] = left;
                left = late;
                late = held[(at * 2) + 1];
                held[(at * 2) + 1] = right;
                right = late;
                at++;
                if (at == ahead)
                {
                    at = 0;
                }
            }

            float gain = 1 - applied;
            stereo[index] = left * gain;
            stereo[index + 1] = right * gain;
            deepest = MathF.Max(deepest, applied);
        }

        _at = at;
        _cut = cut;
        _applied = applied;
        _slope = slope;
        _hold = hold;
        if (frames > 0)
        {
            _input = InputGain;
        }

        return deepest;
    }

    /// <summary>Lets go of any cut and of the frames held back, and takes the input gain at once, as before the first block.</summary>
    public void StartAgain()
    {
        Array.Clear(_held);
        Array.Clear(_heldCut);
        _cut = 0;
        _applied = 0;
        _slope = 0;
        _hold = 0;
        _input = InputGain;
    }

    /// <summary>
    /// A block that stays under the ceiling at the input gain, with no cut held and the input gain not moving, only takes that gain
    /// and its place behind the frames held back: the loop over its frames would change nothing else. True when it was so.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private bool TryPassUnder(Span<float> stereo, int frames)
    {
        float ceiling = Math.Clamp(Ceiling, 0, FullScale);
        float input = _input;
        float loudest = MaxSize(stereo);
        if (loudest * input > ceiling || stereo.Length < _held.Length)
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

        if (_held.Length > 0)
        {
            // The frames held back go out first and the block's last ones are held in their place, oldest first.
            Span<float> held = _held;
            Span<float> last = stackalloc float[held.Length];
            Span<float> tail = stereo.Slice(stereo.Length - held.Length);
            tail.CopyTo(last);
            Span<float> rest = stereo.Slice(0, stereo.Length - held.Length);
            Span<float> moved = stereo.Slice(held.Length);
            rest.CopyTo(moved);
            int first = _at * 2;
            Span<float> older = held.Slice(first);
            Span<float> newer = held.Slice(0, first);
            Span<float> front = stereo.Slice(held.Length - first);
            older.CopyTo(stereo);
            newer.CopyTo(front);
            last.CopyTo(held);
            _at = 0;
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
