namespace Straylight.Extensions.Foliage.Plants;

/// <summary>A plant without wood: cards that stand up from one root.</summary>
internal struct TuftShape
{
    public StrokeType Stroke;
    public int Cards;

    /// <summary>A card's width in metres.</summary>
    public float Width;

    /// <summary>Degrees the cards lean out.</summary>
    public float Lean;

    /// <summary>How far their tips hang over, from 0 to 1.</summary>
    public float Curve;

    /// <summary>How far from the middle they root, in metres.</summary>
    public float Spread;

    /// <summary>How many carry a flower.</summary>
    public int Heads;
    public int PaintSeed;
}
