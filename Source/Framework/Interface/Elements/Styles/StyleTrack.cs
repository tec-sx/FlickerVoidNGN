namespace Straylight.Framework.Elements.Styles;

/// <summary>A column or a row of a grid: how its size is found, and the length, the part or the share.</summary>
public readonly struct StyleTrack
{
    public readonly StyleSizeType Type;
    public readonly float Amount;

    public StyleTrack(StyleSizeType type, float amount)
    {
        Type = type;
        Amount = amount;
    }
}
