namespace Straylight.Framework.Elements.Styles;

/// <summary>Colours that run into each other over a box, along a line or out from a point; places are parts of the box, from 0 to 1.</summary>
public sealed class StyleGradient
{
    public const int MostColors = 4;

    public bool IsRound;
    public float StartX;
    public float StartY;

    /// <summary>Where a line ends, or how far a round one reaches across and down.</summary>
    public float EndX;
    public float EndY;

    public readonly uint[] Colors = new uint[MostColors];
    public readonly float[] Stops = new float[MostColors];
}
