using System;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>A one-pole low-pass filter over interleaved stereo; its state, the last sample of each ear, is kept by the caller.</summary>
internal static class LowPass
{
    /// <summary>A filter's memory smaller than this, some 300 dB down, is silence.</summary>
    private const float Silence = 1e-15f;

    /// <summary>
    /// Filters the block in place at the cutoff in hertz. At or above <see cref="AudioFormat.NoCutoff"/> it only follows the signal,
    /// so a later cutoff starts without a click.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static void Process(Span<float> stereo, float cutoff, ref float left, ref float right)
    {
        if (cutoff >= AudioFormat.NoCutoff)
        {
            if (stereo.Length >= 2)
            {
                left = stereo[stereo.Length - 2];
                right = stereo[stereo.Length - 1];
            }

            return;
        }

        float amount = 1 - MathF.Exp(-2 * MathF.PI * cutoff / AudioFormat.SampleRate);
        float heldLeft = left;
        float heldRight = right;
        for (int index = 0; index + 1 < stereo.Length; index += 2)
        {
            heldLeft += amount * (stereo[index] - heldLeft);
            heldRight += amount * (stereo[index + 1] - heldRight);
            stereo[index] = heldLeft;
            stereo[index + 1] = heldRight;
        }

        // A filter dying away into silence stops at 0 instead of sinking into the subnormal numbers, which are many times slower.
        if (MathF.Abs(heldLeft) < Silence)
        {
            heldLeft = 0;
        }

        if (MathF.Abs(heldRight) < Silence)
        {
            heldRight = 0;
        }

        left = heldLeft;
        right = heldRight;
    }
}
