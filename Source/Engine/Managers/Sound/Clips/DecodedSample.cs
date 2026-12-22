using System;
using System.Runtime.CompilerServices;

using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>What a decoder keeps of a sample it read from a file.</summary>
internal static class DecodedSample
{
    /// <summary>The sample held between -1 and 1; one that is not finite is silence, as it would end the mix it reached.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Hold(float value)
    {
        if (!Finite.Is(value))
        {
            return 0;
        }

        return Math.Clamp(value, -1, 1);
    }
}
