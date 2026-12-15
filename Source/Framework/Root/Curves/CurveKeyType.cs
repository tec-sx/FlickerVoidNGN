namespace Straylight.Framework.Curves;

/// <summary>How a curve leaves a key for the next: smoothly, in a straight line, holding its value, or at the slopes it gives.</summary>
public enum CurveKeyType : byte
{
    Smooth,
    Linear,
    Constant,
    Free,
}
