using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Mathematics;

/// <summary>How what works round a place, as a brush, fades out toward the end of its reach.</summary>
public static class Falloff
{
    /// <summary>
    /// All, 1, within the hard part of a radius, then smoothly down to nothing at its end. The falloff is the soft part's share of the
    /// radius: 0 is hard to its end, 1 soft from its middle.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float GetWeight(float distance, float radius, float falloff)
    {
        float inner = radius * (1 - falloff);
        if (distance <= inner)
        {
            return 1;
        }

        if (distance >= radius)
        {
            return 0;
        }

        float share = (distance - inner) / (radius - inner);
        return 1 - (share * share * (3 - (2 * share)));
    }
}
