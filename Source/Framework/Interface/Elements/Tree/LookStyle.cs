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

    /// <summary>Whether the fill and the line are in the colour of the words around, as solid as their own.</summary>
    public bool IsFillOfText;
    public bool IsLineOfText;
    public PaintSides LineWidths;
    public PaintCorners Corners;
    public PaintGlow Glow;
    public bool IsGlowOfText;

    /// <summary>What is left of it and of all in it.</summary>
    public PaintCut Cut;

    /// <summary>The glitch over it and all in it, and the seconds from one burst of it to the next, 0 for one that never stops.</summary>
    public PaintGlitch Glitch;
    public float GlitchEvery;

    /// <summary>The ripple that runs from where it is pressed: all but where and when; none where it takes no time.</summary>
    public PaintRipple Ripple;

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

    /// <summary>How long it waits before, and how much longer than the item before it in a list.</summary>
    public float TransitionAfter;
    public float TransitionEach;

    /// <summary>Whether it changes evenly, instead of quickly first and gently last.</summary>
    public bool IsEven;

    public bool IsHidden;
    public bool IsClipped;
    public StyleHitsType Hits;

    /// <summary>How a picture is fitted into its box.</summary>
    public StyleFitType Fit;
    public byte LineEnds;
    public byte LineJoins;

    public static LookStyle CreateDefault()
    {
        LookStyle style = default;
        style.Opacity = 1;
        style.Scale = Vector2.One;
        style.Origin = new Vector2(0.5f, 0.5f);
        style.Cut = PaintCut.CreateWhole();
        style.Glitch.Slice = StyleEffectReader.UsualSlice;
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

    /// <summary>Whether two are drawn in the same place and as solid.</summary>
    public static bool IsSamePlace(in LookStyle left, in LookStyle right)
    {
        return left.Offset == right.Offset
            && left.Scale == right.Scale
            && left.Turn == right.Turn
            && left.Origin == right.Origin
            && left.Opacity == right.Opacity;
    }

    /// <summary>Whether two look the same but for where they are drawn and how solid.</summary>
    public static bool IsSameLook(in LookStyle left, in LookStyle right)
    {
        return ReferenceEquals(left.FillData, right.FillData)
            && left.Fill == right.Fill
            && left.Line == right.Line
            && left.IsFillOfText == right.IsFillOfText
            && left.IsLineOfText == right.IsLineOfText
            && left.LineWidths.Equals(right.LineWidths)
            && left.Corners.Equals(right.Corners)
            && left.Glow.Equals(right.Glow)
            && left.IsGlowOfText == right.IsGlowOfText
            && left.Cut.Equals(right.Cut)
            && left.Glitch.Equals(right.Glitch)
            && left.GlitchEvery == right.GlitchEvery
            && left.Ripple.Equals(right.Ripple)
            && left.IsHidden == right.IsHidden
            && left.IsClipped == right.IsClipped
            && left.Hits == right.Hits
            && left.Fit == right.Fit
            && left.LineEnds == right.LineEnds
            && left.LineJoins == right.LineJoins;
    }

    /// <summary>Puts it part of the way from another; what is hidden at one end shows on the way.</summary>
    public void Mix(in LookStyle from, float amount)
    {
        Fill = PaintColor.Mix(from.Fill, Fill, amount);
        Line = PaintColor.Mix(from.Line, Line, amount);
        LineWidths = PaintSides.Mix(from.LineWidths, LineWidths, amount);
        Corners = PaintCorners.Mix(from.Corners, Corners, amount);
        Glow = PaintGlow.Mix(from.Glow, Glow, amount);
        Cut = PaintCut.Mix(from.Cut, Cut, amount);
        Glitch = PaintGlitch.Mix(from.Glitch, Glitch, amount);
        Offset = Vector2.Lerp(from.Offset, Offset, amount);
        Scale = Vector2.Lerp(from.Scale, Scale, amount);
        Origin = Vector2.Lerp(from.Origin, Origin, amount);
        Turn = from.Turn + ((Turn - from.Turn) * amount);
        Opacity = from.Opacity + ((Opacity - from.Opacity) * amount);
        IsHidden = IsHidden && from.IsHidden;
    }
}
