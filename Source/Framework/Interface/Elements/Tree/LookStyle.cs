using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What an element's styles say of how it is drawn, which moves nothing around it.</summary>
internal struct LookStyle
{
    /// <summary>A gradient or a picture instead of the fill's colour: a <see cref="StyleGradient"/> or a <see cref="StylePicture"/>.</summary>
    public object? FillData;

    public PaintColor Fill;
    public PaintColor Line;
    public PaintSides LineWidths;
    public PaintCorners Corners;

    /// <summary>How far from its place it is drawn.</summary>
    public Vector2 Offset;
    public Vector2 Scale;

    /// <summary>Degrees, the way a clock turns.</summary>
    public float Turn;

    /// <summary>The point it turns and grows about, as a part of its box.</summary>
    public Vector2 Origin;

    public float Opacity;

    /// <summary>How long it takes to look otherwise, in seconds; 0 for at once.</summary>
    public float TransitionSeconds;

    /// <summary>Whether it changes evenly, instead of quickly first and gently last.</summary>
    public bool IsEven;

    public bool IsHidden;
    public bool IsClipped;
    public StyleHitsType Hits;
    public byte LineEnds;
    public byte LineJoins;

    public static LookStyle CreateDefault()
    {
        LookStyle style = default;
        style.Opacity = 1;
        style.Scale = Vector2.One;
        style.Origin = new Vector2(0.5f, 0.5f);
        return style;
    }

    /// <summary>Whether it is drawn elsewhere, larger, turned or fainter than the element it lies in.</summary>
    public readonly bool IsMoved
    {
        get
        {
            return Offset != Vector2.Zero || Scale != Vector2.One || Turn != 0 || Opacity != 1;
        }
    }
}
