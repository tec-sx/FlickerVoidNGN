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
}
