using System;
using System.Numerics;

namespace Straylight.Framework.Elements.Input;

/// <summary>
/// Which of two boxes the eye expects next in a direction. What lies straight ahead comes before what lies aside, unless that is
/// passed already before the one ahead begins.
/// </summary>
internal static class FocusFinder
{
    // How much further ahead counts than aside.
    private const float AheadWeight = 13;

    /// <summary>Turns a box so that the direction asked for runs across, from left to right.</summary>
    public static void Turn(FocusDirectionType direction, ref Vector2 least, ref Vector2 most)
    {
        Vector2 from = least;
        Vector2 to = most;
        switch (direction)
        {
            case FocusDirectionType.Left:
                least = new Vector2(-to.X, from.Y);
                most = new Vector2(-from.X, to.Y);
                break;
            case FocusDirectionType.Up:
                least = new Vector2(-to.Y, from.X);
                most = new Vector2(-from.Y, to.X);
                break;
            case FocusDirectionType.Down:
                least = new Vector2(from.Y, from.X);
                most = new Vector2(to.Y, to.X);
                break;
        }
    }

    /// <summary>Whether a turned box lies ahead of another at all: past it, or straight ahead and at least further than it.</summary>
    public static bool IsAhead(Vector2 fromLeast, Vector2 fromMost, Vector2 least, Vector2 most)
    {
        if (least.X >= fromMost.X)
        {
            return true;
        }

        return IsStraight(fromLeast, fromMost, least, most) && fromLeast.X < least.X && fromMost.X < most.X;
    }

    /// <summary>Whether one box ahead is to be taken rather than another.</summary>
    public static bool IsBetter(FocusDirectionType direction, Vector2 fromLeast, Vector2 fromMost, Vector2 least, Vector2 most, Vector2 bestLeast, Vector2 bestMost)
    {
        bool isStraight = IsStraight(fromLeast, fromMost, least, most);
        bool isBestStraight = IsStraight(fromLeast, fromMost, bestLeast, bestMost);
        if (isStraight != isBestStraight)
        {
            bool isAcross = direction == FocusDirectionType.Left || direction == FocusDirectionType.Right;
            if (isStraight)
            {
                return isAcross || GetGap(fromMost, least) < bestMost.X - fromMost.X;
            }

            return !isAcross && GetGap(fromMost, bestLeast) >= most.X - fromMost.X;
        }

        return GetDistance(fromLeast, fromMost, least, most) < GetDistance(fromLeast, fromMost, bestLeast, bestMost);
    }

    /// <summary>How far a box is from another whatever the direction, for what is nearest to one that is gone.</summary>
    public static float GetNearness(Vector2 fromLeast, Vector2 fromMost, Vector2 least, Vector2 most)
    {
        return Vector2.DistanceSquared(fromLeast + fromMost, least + most);
    }

    // Whether the two lie side by side along the way.
    private static bool IsStraight(Vector2 fromLeast, Vector2 fromMost, Vector2 least, Vector2 most)
    {
        return most.Y > fromLeast.Y && least.Y < fromMost.Y;
    }

    private static float GetGap(Vector2 fromMost, Vector2 least)
    {
        return MathF.Max(0, least.X - fromMost.X);
    }

    private static float GetDistance(Vector2 fromLeast, Vector2 fromMost, Vector2 least, Vector2 most)
    {
        float ahead = GetGap(fromMost, least);
        float aside = (least.Y + most.Y - fromLeast.Y - fromMost.Y) * 0.5f;
        return (AheadWeight * ahead * ahead) + (aside * aside);
    }
}
