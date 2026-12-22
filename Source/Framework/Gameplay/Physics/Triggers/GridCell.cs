using System;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Gameplay.Physics.Triggers;

/// <summary>
/// Cells of the ground grids that areas, near-by searches and walkable tiles are kept in: their numbers stop far short of the largest
/// one, so a loop over the cells of any range ends.
/// </summary>
public static class GridCell
{
    private const float Most = 1 << 24;

    /// <summary>The cell of a coordinate along x or z; one beyond what a grid holds is in its last cell, and one that is no number in cell 0.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Of(float coordinate, float size)
    {
        float cell = MathF.Floor(coordinate / size);
        return (int)Math.Clamp(cell, -Most, Most);
    }

    /// <summary>How many cells lie between the two along x and along z, both counted.</summary>
    public static long Count(int firstX, int lastX, int firstZ, int lastZ)
    {
        return ((long)lastX - firstX + 1) * ((long)lastZ - firstZ + 1);
    }
}
