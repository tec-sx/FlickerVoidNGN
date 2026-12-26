using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What an element's styles say of the texts and icons in it; what it leaves unsaid is as in the element around it.</summary>
internal struct WordStyle
{
    /// <summary>Which of the fields it says, a bit for each <see cref="StylePropertyType"/> from <see cref="StylePropertyType.Color"/> on.</summary>
    public ushort Said;

    public StyleAlignType Align;
    public bool IsUnderlined;
    public bool IsStruck;
    public bool IsWrapped;

    /// <summary>Whether what doesn't fit ends in three dots.</summary>
    public bool IsTrimmed;

    public PaintColor Color;
    public string? Family;
    public float Size;
    public int Weight;

    /// <summary>The room after each letter, in thousandths of the size.</summary>
    public float Spacing;

    /// <summary>How high a line is, times the font's own height.</summary>
    public float LineHeight;

    public static WordStyle CreateRoot()
    {
        WordStyle style = default;
        style.Said = ushort.MaxValue;
        style.Align = StyleAlignType.Start;
        style.IsWrapped = true;
        style.Color = PaintColor.White;
        style.Size = 17;
        style.Weight = 400;
        style.LineHeight = 1;
        return style;
    }

    public static ushort GetBit(StylePropertyType property)
    {
        return (ushort)(1 << ((int)property - (int)StylePropertyType.Color));
    }

    /// <summary>Whether it says a colour itself.</summary>
    public readonly bool HasColor
    {
        get
        {
            return (Said & GetBit(StylePropertyType.Color)) != 0;
        }
    }

    /// <summary>Takes from the element around it what is not said yet.</summary>
    public void Inherit(in WordStyle around)
    {
        int missing = around.Said & ~Said;
        if (missing == 0)
        {
            return;
        }

        if ((missing & GetBit(StylePropertyType.Color)) != 0)
        {
            Color = around.Color;
        }

        if ((missing & GetBit(StylePropertyType.Font)) != 0)
        {
            Family = around.Family;
        }

        if ((missing & GetBit(StylePropertyType.FontSize)) != 0)
        {
            Size = around.Size;
        }

        if ((missing & GetBit(StylePropertyType.FontWeight)) != 0)
        {
            Weight = around.Weight;
        }

        if ((missing & GetBit(StylePropertyType.LetterSpacing)) != 0)
        {
            Spacing = around.Spacing;
        }

        if ((missing & GetBit(StylePropertyType.LineHeight)) != 0)
        {
            LineHeight = around.LineHeight;
        }

        if ((missing & GetBit(StylePropertyType.TextAlign)) != 0)
        {
            Align = around.Align;
        }

        if ((missing & GetBit(StylePropertyType.Underline)) != 0)
        {
            IsUnderlined = around.IsUnderlined;
        }

        if ((missing & GetBit(StylePropertyType.Strike)) != 0)
        {
            IsStruck = around.IsStruck;
        }

        if ((missing & GetBit(StylePropertyType.Wrap)) != 0)
        {
            IsWrapped = around.IsWrapped;
        }

        if ((missing & GetBit(StylePropertyType.Trim)) != 0)
        {
            IsTrimmed = around.IsTrimmed;
        }

        Said |= (ushort)missing;
    }

    /// <summary>Whether two say the same of how texts are written, whatever their colour.</summary>
    public static bool IsSameWriting(in WordStyle left, in WordStyle right)
    {
        ushort color = GetBit(StylePropertyType.Color);
        return (left.Said | color) == (right.Said | color)
            && ReferenceEquals(left.Family, right.Family)
            && left.Size == right.Size
            && left.Weight == right.Weight
            && left.Spacing == right.Spacing
            && left.LineHeight == right.LineHeight
            && left.Align == right.Align
            && left.IsUnderlined == right.IsUnderlined
            && left.IsStruck == right.IsStruck
            && left.IsWrapped == right.IsWrapped
            && left.IsTrimmed == right.IsTrimmed;
    }
}
