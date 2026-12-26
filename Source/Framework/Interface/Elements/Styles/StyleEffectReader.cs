using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Styles;

/// <summary>Reads the properties that make a box more than a box: its glow, what is cut out of it and the patterns that fill it.</summary>
internal static class StyleEffectReader
{
    /// <summary>The word of a sweep said as a part of the sweep there is, instead of in degrees.</summary>
    public const byte Part = 1;

    /// <summary>How far a glitch's colours part, of how far its slices slip, where nothing is said of it.</summary>
    public const float SplitOfSlip = 0.35f;

    /// <summary>How high a glitch's slices are where nothing is said of it.</summary>
    public const float UsualSlice = 6;

    // 12 $accent, 0 6 24 #00000080 for one that lies aside, inside 12 $accent, the numbers or the colour alone, or none.
    public static void ReadGlow(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes how far it reaches and its colour, 12 $accent, with how far aside it lies before them, 0 6 24 #00000080, or inside before them; or none";
        if (words.Count == 1 && words[0] == "none")
        {
            value.HasNumbers = true;
            value.HasColor = true;
            return;
        }

        int at = 0;
        if (words[0] == "inside")
        {
            value.Word = 1;
            at = 1;
        }

        float[] numbers = new float[3];
        int count = 0;
        float number;
        while (count < 3 && at < words.Count && StyleValueReader.TryReadNumber(words[at], out number))
        {
            numbers[count] = number;
            count++;
            at++;
        }

        if (count == 2 || (count == 0 && value.Word != 0) || (count > 0 && numbers[count - 1] < 0))
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }

        if (count > 0)
        {
            value.HasNumbers = true;
            value.Number = numbers[count - 1];
        }

        if (count == 3)
        {
            value.Second = numbers[0];
            value.Third = numbers[1];
        }

        if (at < words.Count)
        {
            StyleValueReader.ReadColorOrText(declaration, words, at, ref value);
        }
    }

    // 270 or 45 315, degrees from the top the way a clock turns, or 75% of the sweep said before, the whole turn where there is none.
    public static void ReadSweep(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes the degrees from the top it goes to, 270, those it goes from and to, 45 315, or a part of the sweep there is, 75%";
        value.HasNumbers = true;
        if (words.Count == 1 && Letters.EndsWith(words[0], '%'))
        {
            value.Word = Part;
            value.Number = StyleValueReader.ReadPart(declaration, words[0]);
            return;
        }

        if (words.Count > 2 || !StyleValueReader.TryReadNumber(words[words.Count - 1], out value.Second))
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }

        if (words.Count == 2 && !StyleValueReader.TryReadNumber(words[0], out value.Number))
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }
    }

    // 10 4, with down or around after them, or lean 20; or none.
    public static void ReadSegments(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes how many there are and the gap between them, 10 4, with down, around or lean 20 after them; or none";
        value.HasNumbers = true;
        value.Number = 1;
        if (words.Count == 1 && words[0] == "none")
        {
            return;
        }

        if (words.Count < 2 || !StyleValueReader.TryReadNumber(words[1], out value.Second) || value.Second < 0)
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }

        value.Number = StyleValueReader.ReadCount(declaration, words[0]);
        for (int i = 2; i < words.Count; i++)
        {
            if (words[i] == "down")
            {
                value.Word = (byte)PaintSegmentType.Down;
            }
            else if (words[i] == "around")
            {
                value.Word = (byte)PaintSegmentType.Around;
            }
            else if (words[i] == "lean" && i + 1 < words.Count && StyleValueReader.TryReadNumber(words[i + 1], out value.Third))
            {
                i++;
            }
            else
            {
                throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
            }
        }
    }

    // 40%, or 40% 90 for one that grows down.
    public static void ReadReveal(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        if (words.Count > 2)
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), "it takes the part shown, 40%, and the way it grows in degrees, 0 to the right and 90 down");
        }

        value.Number = StyleValueReader.ReadPart(declaration, words[0]);
        if (words.Count == 2)
        {
            value.HasNumbers = true;
            value.Second = StyleValueReader.ReadNumber(declaration, words[1]);
        }
    }

    // 10, or 10 6 4 for how far slices slip, how high they are and how far the colours part, with every 5s for bursts; or none.
    public static void ReadGlitch(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes how far slices slip, 10, with how high they are and how far the colours part after it, 10 6 4, and every 5s for one that comes in bursts; or none";
        value.HasNumbers = true;
        value.Second = UsualSlice;
        if (words.Count == 1 && words[0] == "none")
        {
            return;
        }

        float[] numbers = new float[3];
        int count = 0;
        float number;
        while (count < 3 && count < words.Count && StyleValueReader.TryReadNumber(words[count], out number) && number >= 0)
        {
            numbers[count] = number;
            count++;
        }

        bool isEvery = words.Count == count + 2 && words[count] == "every" && StyleValueReader.TryReadSeconds(words[count + 1], out value.Fourth);
        if (count == 0 || (count != words.Count && !isEvery))
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }

        value.Number = numbers[0];
        value.Third = numbers[0] * SplitOfSlip;
        if (count > 1)
        {
            value.Second = numbers[1];
        }

        if (count > 2)
        {
            value.Third = numbers[2];
        }
    }

    // 4 $accent, or 4 300 $accent 0.8s for how far it moves things, how far it runs, its light and how long it takes; or none.
    public static void ReadRipple(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes how far it moves things and its light, 4 $accent, with how far it runs between them and how long it takes at the end, 4 300 $accent 0.8s; or none";
        const float UsualSeconds = 0.6f;
        value.HasNumbers = true;
        if (words.Count == 1 && words[0] == "none")
        {
            return;
        }

        int count = words.Count;
        value.Third = UsualSeconds;
        float seconds;
        if (StyleValueReader.TryReadSeconds(words[count - 1], out seconds))
        {
            value.Third = seconds;
            count--;
        }

        if (count == 0 || !StyleValueReader.TryReadNumber(words[0], out value.Number) || value.Number < 0)
        {
            throw StyleValueReader.Wrong(declaration, string.Join(" ", words), Wanted);
        }

        int at = 1;
        if (at < count && StyleValueReader.TryReadNumber(words[at], out value.Second))
        {
            at++;
        }

        if (at < count)
        {
            List<string> color = words.GetRange(at, count - at);
            value.Color = StyleValueReader.ReadColor(declaration, color, 0);
        }
    }

    /// <summary>A pattern by its function's name and what stands in its brackets, or null when the name is no pattern's.</summary>
    public static StylePattern? ReadPattern(StyleDeclaration declaration, string function, List<string> arguments)
    {
        StylePattern pattern = new StylePattern();
        bool hasTurn = false;
        bool hasWidth = true;
        string example;
        switch (function)
        {
            case "stripes":
                pattern.Type = PaintPatternType.Stripes;
                hasTurn = true;
                example = "stripes(-45, 12, 4, $accent), the way they run, how far apart they are, how wide";
                break;
            case "grid":
                pattern.Type = PaintPatternType.Grid;
                example = "grid(32, 1, $rule), how far apart its lines are, how wide";
                break;
            case "dots":
                pattern.Type = PaintPatternType.Dots;
                example = "dots(12, 3, $rule), how far apart they are, how far each reaches from its middle";
                break;
            case "hexagons":
                pattern.Type = PaintPatternType.Hexagons;
                example = "hexagons(24, 1, $rule), how wide each is, how wide the lines between them";
                break;
            case "halftone":
                pattern.Type = PaintPatternType.Halftone;
                hasTurn = true;
                hasWidth = false;
                example = "halftone(90, 10, $accent), the way the dots grow, how far apart they are";
                break;
            default:
                return null;
        }

        int numbers = 1;
        if (hasTurn)
        {
            numbers++;
        }

        if (hasWidth)
        {
            numbers++;
        }

        if (arguments.Count != numbers + 1 && arguments.Count != numbers + 2)
        {
            throw StyleValueReader.Wrong(declaration, "it is written " + example + ", and its colour, with the one between after it.");
        }

        int at = 0;
        if (hasTurn)
        {
            pattern.Turn = StyleValueReader.ReadNumber(declaration, arguments[at]);
            at++;
        }

        pattern.Cell = StyleValueReader.ReadNumber(declaration, arguments[at]);
        at++;
        if (hasWidth)
        {
            pattern.Width = StyleValueReader.ReadNumber(declaration, arguments[at]);
            at++;
        }

        if (!(pattern.Cell > 0))
        {
            throw StyleValueReader.Wrong(declaration, "a pattern repeats after more than 0.");
        }

        pattern.Color = ReadColor(declaration, arguments[at]);
        at++;
        if (at < arguments.Count)
        {
            pattern.Behind = ReadColor(declaration, arguments[at]);
        }

        return pattern;
    }

    private static uint ReadColor(StyleDeclaration declaration, string argument)
    {
        List<string> words = StyleValueReader.Split(argument, ' ');
        return StyleValueReader.ReadColor(declaration, words, 0);
    }
}
