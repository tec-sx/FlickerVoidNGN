using System;
using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>
/// The styles elements have now, each once however many share it, as three tables beside each other: what laying out reads, what
/// drawing reads and what texts read. A row is found once for each set of rules that holds and kept while its view lives.
/// </summary>
internal sealed class StyleTable
{
    public LayoutStyle[] Layouts = new LayoutStyle[64];
    public LookStyle[] Looks = new LookStyle[64];
    public WordStyle[] Words = new WordStyle[64];

    private int[] _free = new int[16];
    private int _freeCount;
    private int _count;

    /// <summary>Adds a row and returns its number.</summary>
    public int Add(in LayoutStyle layout, in LookStyle look, in WordStyle words)
    {
        int row;
        if (_freeCount > 0)
        {
            _freeCount--;
            row = _free[_freeCount];
        }
        else
        {
            row = _count;
            _count++;
            if (row == Layouts.Length)
            {
                Array.Resize(ref Layouts, row * 2);
                Array.Resize(ref Looks, row * 2);
                Array.Resize(ref Words, row * 2);
            }
        }

        Layouts[row] = layout;
        Looks[row] = look;
        Words[row] = words;
        return row;
    }

    public void Remove(int row)
    {
        Layouts[row] = default;
        Looks[row] = default;
        Words[row] = default;
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _freeCount * 2);
        }

        _free[_freeCount] = row;
        _freeCount++;
    }

    /// <summary>Says a property of the three records, over what they said.</summary>
    public static void Apply(in StyleValue value, ref LayoutStyle layout, ref LookStyle look, ref WordStyle words)
    {
        switch (value.Property)
        {
            case StylePropertyType.Layout:
                layout.Layout = (StyleLayoutType)value.Word;
                break;
            case StylePropertyType.Width:
                layout.WidthType = (StyleSizeType)value.Word;
                layout.Width = value.Number;
                break;
            case StylePropertyType.Height:
                layout.HeightType = (StyleSizeType)value.Word;
                layout.Height = value.Number;
                break;
            case StylePropertyType.Size:
                layout.WidthType = (StyleSizeType)value.Word;
                layout.HeightType = (StyleSizeType)value.SecondWord;
                layout.Width = value.Number;
                layout.Height = value.Second;
                break;
            case StylePropertyType.MinWidth:
                layout.MinWidth = value.Number;
                break;
            case StylePropertyType.MaxWidth:
                layout.MaxWidth = value.Number;
                break;
            case StylePropertyType.MinHeight:
                layout.MinHeight = value.Number;
                break;
            case StylePropertyType.MaxHeight:
                layout.MaxHeight = value.Number;
                break;
            case StylePropertyType.Margin:
                layout.Margin = GetSides(value);
                break;
            case StylePropertyType.Padding:
                layout.Padding = GetSides(value);
                break;
            case StylePropertyType.Gap:
                layout.Gap = new Vector2(value.Number, value.Second);
                break;
            case StylePropertyType.Align:
                Set(ref layout.AlignAcross, value.Word);
                Set(ref layout.AlignDown, value.SecondWord);
                break;
            case StylePropertyType.Items:
                Set(ref layout.ItemsAcross, value.Word);
                Set(ref layout.ItemsDown, value.SecondWord);
                break;
            case StylePropertyType.Justify:
                layout.Justify = (StyleJustifyType)value.Word;
                break;
            case StylePropertyType.Columns:
                layout.Columns = (StyleTrack[]?)value.Data;
                break;
            case StylePropertyType.Rows:
                layout.Rows = (StyleTrack[]?)value.Data;
                break;
            case StylePropertyType.Column:
                layout.Column = GetCount(value.Number, 0);
                break;
            case StylePropertyType.Row:
                layout.Row = GetCount(value.Number, 0);
                break;
            case StylePropertyType.ColumnSpan:
                layout.ColumnSpan = GetCount(value.Number, 1);
                break;
            case StylePropertyType.RowSpan:
                layout.RowSpan = GetCount(value.Number, 1);
                break;
            case StylePropertyType.Visible:
                layout.IsVisible = value.Word != 0;
                break;
            default:
                ApplyLook(value, ref look, ref words);
                break;
        }
    }

    private static void ApplyLook(in StyleValue value, ref LookStyle look, ref WordStyle words)
    {
        switch (value.Property)
        {
            case StylePropertyType.Hidden:
                look.IsHidden = value.Word != 0;
                break;
            case StylePropertyType.X:
                look.Offset.X = value.Number;
                break;
            case StylePropertyType.Y:
                look.Offset.Y = value.Number;
                break;
            case StylePropertyType.Scale:
                look.Scale = new Vector2(value.Number, value.Second);
                break;
            case StylePropertyType.Turn:
                look.Turn = value.Number;
                break;
            case StylePropertyType.Origin:
                look.Origin = new Vector2(value.Number, value.Second);
                break;
            case StylePropertyType.Opacity:
                look.Opacity = Math.Clamp(value.Number, 0, 1);
                break;
            case StylePropertyType.Clip:
                look.IsClipped = value.Word != 0;
                break;
            case StylePropertyType.Hits:
                look.Hits = (StyleHitsType)value.Word;
                break;
            case StylePropertyType.Fill:
                look.FillData = value.Data;
                look.Fill = new PaintColor(value.Color);
                look.IsFillOfText = value.IsOfText;
                break;
            case StylePropertyType.Line:
                if (value.HasColor)
                {
                    look.Line = new PaintColor(value.Color);
                    look.IsLineOfText = value.IsOfText;
                }

                if (value.HasNumbers)
                {
                    look.LineWidths = GetSides(value);
                }

                break;
            case StylePropertyType.LineEnds:
                look.LineEnds = value.Word;
                break;
            case StylePropertyType.LineJoins:
                look.LineJoins = value.Word;
                break;
            case StylePropertyType.Corners:
                look.Corners = new PaintCorners(value.Number, value.Second, value.Third, value.Fourth);
                break;
            case StylePropertyType.Fit:
                look.Fit = (StyleFitType)value.Word;
                break;
            case StylePropertyType.Glow:
                ApplyGlow(value, ref look);
                break;
            case StylePropertyType.Sweep:
            case StylePropertyType.Segments:
            case StylePropertyType.Reveal:
                ApplyCut(value, ref look.Cut);
                break;
            case StylePropertyType.Glitch:
                ApplyGlitch(value, ref look);
                break;
            case StylePropertyType.Ripple:
                look.Ripple.Push = value.Number;
                look.Ripple.Reach = value.Second;
                look.Ripple.Seconds = value.Third;
                look.Ripple.Color = new PaintColor(value.Color);
                break;
            case StylePropertyType.Transition:
                look.TransitionSeconds = value.Number;
                look.TransitionAfter = value.Second;
                look.TransitionEach = value.Third;
                look.IsEven = value.Word != 0;
                break;
            default:
                ApplyWords(value, ref words);
                break;
        }
    }

    private static void ApplyGlow(in StyleValue value, ref LookStyle look)
    {
        if (value.HasNumbers)
        {
            look.Glow.Reach = value.Number;
            look.Glow.Offset = new Vector2(value.Second, value.Third);
            look.Glow.IsInside = value.Word != 0;
        }

        if (value.HasColor)
        {
            look.Glow.Color = new PaintColor(value.Color);
            look.IsGlowOfText = value.IsOfText;
        }
    }

    private static void ApplyGlitch(in StyleValue value, ref LookStyle look)
    {
        look.Glitch.Slip = value.Number;
        look.Glitch.Split = value.Number * StyleEffectReader.SplitOfSlip;
        if (value.HasNumbers)
        {
            look.Glitch.Slice = value.Second;
            look.Glitch.Split = value.Third;
            look.GlitchEvery = value.Fourth;
        }
    }

    private static void ApplyCut(in StyleValue value, ref PaintCut cut)
    {
        switch (value.Property)
        {
            case StylePropertyType.Sweep:
                if (value.Word == StyleEffectReader.Part)
                {
                    cut.SweepTo = cut.SweepFrom + ((cut.SweepTo - cut.SweepFrom) * Math.Clamp(value.Number, 0, 1));
                    break;
                }

                cut.SweepFrom = value.Number;
                cut.SweepTo = value.Second;
                break;
            case StylePropertyType.Segments:
                cut.Segments = GetCount(value.Number, 0);
                if (value.HasNumbers)
                {
                    cut.Gap = value.Second;
                    cut.Lean = value.Third;
                    cut.Way = (PaintSegmentType)value.Word;
                }

                break;
            default:
                cut.Reveal = Math.Clamp(value.Number, 0, 1);
                if (value.HasNumbers)
                {
                    cut.RevealTurn = value.Second;
                }

                break;
        }
    }

    private static void ApplyWords(in StyleValue value, ref WordStyle words)
    {
        switch (value.Property)
        {
            case StylePropertyType.Color:
                words.Color = new PaintColor(value.Color);
                break;
            case StylePropertyType.Font:
                words.Family = (string?)value.Data;
                break;
            case StylePropertyType.FontSize:
                words.Size = value.Number;
                break;
            case StylePropertyType.FontWeight:
                words.Weight = (int)value.Number;
                break;
            case StylePropertyType.LetterSpacing:
                words.Spacing = value.Number;
                break;
            case StylePropertyType.LineHeight:
                words.LineHeight = value.Number;
                break;
            case StylePropertyType.TextAlign:
                words.Align = (StyleAlignType)value.Word;
                break;
            case StylePropertyType.Underline:
                words.IsUnderlined = value.Word != 0;
                break;
            case StylePropertyType.Strike:
                words.IsStruck = value.Word != 0;
                break;
            case StylePropertyType.Wrap:
                words.IsWrapped = value.Word != 0;
                break;
            case StylePropertyType.Trim:
                words.IsTrimmed = value.Word != 0;
                break;
            default:
                return;
        }

        words.Said |= WordStyle.GetBit(value.Property);
    }

    private static PaintSides GetSides(in StyleValue value)
    {
        return new PaintSides(value.Number, value.Second, value.Third, value.Fourth);
    }

    // A word left out keeps what was said before.
    private static void Set(ref StyleAlignType align, byte word)
    {
        if (word != 0)
        {
            align = (StyleAlignType)word;
        }
    }

    private static ushort GetCount(float number, int least)
    {
        return (ushort)Math.Clamp(number, least, ushort.MaxValue);
    }
}
