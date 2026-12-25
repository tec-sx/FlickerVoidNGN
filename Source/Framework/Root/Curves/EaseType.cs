namespace Straylight.Framework.Curves;

/// <summary>How a move starts and ends: evenly, slowly at its start, slowly at its end, or slowly at both.</summary>
public enum EaseType : byte
{
    Linear,
    EaseIn,
    EaseOut,
    EaseInOut,
}
