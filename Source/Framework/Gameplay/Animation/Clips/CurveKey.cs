namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>A curve's value at a time, in seconds, and how it runs to the next key.</summary>
public readonly struct CurveKey
{
    public readonly float Time;

    public readonly float Value;

    public readonly KeyShape Shape;

    public CurveKey(float time, float value, KeyShape shape)
    {
        Time = time;
        Value = value;
        Shape = shape;
    }
}
