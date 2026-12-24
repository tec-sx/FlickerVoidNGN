using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What an element's styles say of where it lies and how large it is.</summary>
internal struct LayoutStyle
{
    public PaintSides Margin;
    public PaintSides Padding;
    public float Width;
    public float Height;
    public float MinWidth;
    public float MinHeight;
    public float MaxWidth;
    public float MaxHeight;

    /// <summary>The room between two things in it, across and down.</summary>
    public Vector2 Gap;

    /// <summary>A grid's columns and rows; null for one column, and for rows as high as what stands in them.</summary>
    public StyleTrack[]? Columns;
    public StyleTrack[]? Rows;

    /// <summary>The cell of a grid it stands in, counted from 1; 0 for the next free one.</summary>
    public ushort Column;
    public ushort Row;
    public ushort ColumnSpan;
    public ushort RowSpan;

    public StyleLayoutType Layout;
    public StyleSizeType WidthType;
    public StyleSizeType HeightType;
    public StyleAlignType AlignAcross;
    public StyleAlignType AlignDown;
    public StyleAlignType ItemsAcross;
    public StyleAlignType ItemsDown;
    public StyleJustifyType Justify;

    /// <summary>Whether it takes room and shows at all.</summary>
    public bool IsVisible;

    public static LayoutStyle CreateDefault()
    {
        LayoutStyle style = default;
        style.MaxWidth = float.PositiveInfinity;
        style.MaxHeight = float.PositiveInfinity;
        style.ColumnSpan = 1;
        style.RowSpan = 1;
        style.IsVisible = true;
        return style;
    }

    public static bool IsSame(in LayoutStyle left, in LayoutStyle right)
    {
        return left.Margin.Equals(right.Margin)
            && left.Padding.Equals(right.Padding)
            && left.Width == right.Width
            && left.Height == right.Height
            && left.MinWidth == right.MinWidth
            && left.MinHeight == right.MinHeight
            && left.MaxWidth == right.MaxWidth
            && left.MaxHeight == right.MaxHeight
            && left.Gap == right.Gap
            && ReferenceEquals(left.Columns, right.Columns)
            && ReferenceEquals(left.Rows, right.Rows)
            && left.Column == right.Column
            && left.Row == right.Row
            && left.ColumnSpan == right.ColumnSpan
            && left.RowSpan == right.RowSpan
            && left.Layout == right.Layout
            && left.WidthType == right.WidthType
            && left.HeightType == right.HeightType
            && left.AlignAcross == right.AlignAcross
            && left.AlignDown == right.AlignDown
            && left.ItemsAcross == right.ItemsAcross
            && left.ItemsDown == right.ItemsDown
            && left.Justify == right.Justify
            && left.IsVisible == right.IsVisible;
    }

    /// <summary>Puts the lengths part of the way from others to these; what is no length on both sides is at once what it becomes.</summary>
    public void Mix(in LayoutStyle from, float amount)
    {
        Margin = PaintSides.Mix(from.Margin, Margin, amount);
        Padding = PaintSides.Mix(from.Padding, Padding, amount);
        Gap = Vector2.Lerp(from.Gap, Gap, amount);
        if (from.WidthType == WidthType)
        {
            Width = from.Width + ((Width - from.Width) * amount);
        }

        if (from.HeightType == HeightType)
        {
            Height = from.Height + ((Height - from.Height) * amount);
        }
    }
}
