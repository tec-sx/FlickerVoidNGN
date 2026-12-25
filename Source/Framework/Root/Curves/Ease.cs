using System;

namespace Straylight.Framework.Curves;

/// <summary>Turns a share of a move's time into the share of the way it has come; files name an ease as <c>linear</c>, <c>easeIn</c>, <c>easeOut</c> or <c>easeInOut</c>.</summary>
public static class Ease
{
    public static float Apply(EaseType ease, float fraction)
    {
        float t = Math.Clamp(fraction, 0, 1);
        switch (ease)
        {
            case EaseType.EaseIn:
                return t * t;
            case EaseType.EaseOut:
                float left = 1 - t;
                return 1 - (left * left);
            case EaseType.EaseInOut:
                return t * t * (3 - (2 * t));
            default:
                return t;
        }
    }

    public static bool TryParse(string name, out EaseType ease)
    {
        switch (name)
        {
            case "linear":
                ease = EaseType.Linear;
                return true;
            case "easeIn":
                ease = EaseType.EaseIn;
                return true;
            case "easeOut":
                ease = EaseType.EaseOut;
                return true;
            case "easeInOut":
                ease = EaseType.EaseInOut;
                return true;
            default:
                ease = EaseType.Linear;
                return false;
        }
    }

    public static string GetName(EaseType ease)
    {
        switch (ease)
        {
            case EaseType.EaseIn:
                return "easeIn";
            case EaseType.EaseOut:
                return "easeOut";
            case EaseType.EaseInOut:
                return "easeInOut";
            default:
                return "linear";
        }
    }
}
