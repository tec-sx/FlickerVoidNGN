using System;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>The ease of fades and smooth blends: slow at both ends, half way at half time.</summary>
internal static class Ease
{
    public static float InOut(float amount)
    {
        float clamped = Math.Clamp(amount, 0, 1);
        return clamped * clamped * (3 - (2 * clamped));
    }
}
