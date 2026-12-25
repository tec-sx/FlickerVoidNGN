namespace Straylight.Framework.Curves;

/// <summary>A value at a time, and how the curve leaves it; a free key also gives the slopes it arrives and leaves at.</summary>
public struct CurveKey
{
    public float Time;
    public float Value;
    public CurveKeyType Type;

    /// <summary>The slope the curve arrives at, for a free key: value per unit of time.</summary>
    public float In;

    /// <summary>The slope the curve leaves at, for a free key.</summary>
    public float Out;

    public CurveKey(float time, float value)
    {
        Time = time;
        Value = value;
        Type = CurveKeyType.Smooth;
    }

    public CurveKey(float time, float value, CurveKeyType type)
    {
        Time = time;
        Value = value;
        Type = type;
    }
}
