using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Styles;

/// <summary>Reads what a style's file says a property is.</summary>
public static class StyleValueReader
{
    private const uint Opaque = 0xFF000000;

    /// <summary>The value of a declaration whose variables were put in; what is wrong in it is thrown as a <see cref="MarkupException"/>.</summary>
    public static StyleValue Read(StyleDeclaration declaration, string text)
    {
        StylePropertyType property = StyleProperties.Find(declaration.Name);
        if (property == StylePropertyType.None)
        {
            throw Wrong(declaration, "there is no property '" + declaration.Name + "'.");
        }

        StyleValue value = default;
        value.Property = property;
        List<string> words = Split(text, ' ');
        switch (property)
        {
            case StylePropertyType.Layout:
                value.Word = (byte)ReadLayout(declaration, words);
                break;
            case StylePropertyType.Width:
            case StylePropertyType.Height:
                StyleTrack length = ReadTrack(declaration, One(declaration, words), true);
                value.Word = (byte)length.Type;
                value.Number = length.Amount;
                break;
            case StylePropertyType.Size:
                ReadSize(declaration, words, ref value);
                break;
            case StylePropertyType.Margin:
            case StylePropertyType.Padding:
                ReadSides(declaration, words, ref value);
                break;
            case StylePropertyType.Gap:
            case StylePropertyType.Scale:
            case StylePropertyType.Origin:
                ReadPair(declaration, words, ref value);
                break;
            case StylePropertyType.Align:
            case StylePropertyType.Items:
                ReadAlign(declaration, words, ref value);
                break;
            case StylePropertyType.TextAlign:
                ReadAlign(declaration, words, ref value);
                break;
            case StylePropertyType.Justify:
                value.Word = (byte)ReadJustify(declaration, words);
                break;
            case StylePropertyType.Columns:
            case StylePropertyType.Rows:
                value.Data = ReadTracks(declaration, words);
                break;
            case StylePropertyType.Visible:
            case StylePropertyType.Hidden:
            case StylePropertyType.Clip:
            case StylePropertyType.Underline:
            case StylePropertyType.Strike:
            case StylePropertyType.Wrap:
            case StylePropertyType.Trim:
                value.Word = ReadSwitch(declaration, One(declaration, words));
                break;
            case StylePropertyType.Hits:
                value.Word = (byte)ReadHits(declaration, words);
                break;
            case StylePropertyType.Fill:
                ReadFill(declaration, words, ref value);
                break;
            case StylePropertyType.Line:
                ReadLine(declaration, words, ref value);
                break;
            case StylePropertyType.LineEnds:
            case StylePropertyType.LineJoins:
                value.Word = ReadLineShape(declaration, One(declaration, words));
                break;
            case StylePropertyType.Corners:
                ReadCorners(declaration, words, ref value);
                break;
            case StylePropertyType.Fit:
                value.Word = (byte)ReadFit(declaration, words);
                break;
            case StylePropertyType.Glow:
                StyleEffectReader.ReadGlow(declaration, words, ref value);
                break;
            case StylePropertyType.Sweep:
                StyleEffectReader.ReadSweep(declaration, words, ref value);
                break;
            case StylePropertyType.Segments:
                StyleEffectReader.ReadSegments(declaration, words, ref value);
                break;
            case StylePropertyType.Reveal:
                StyleEffectReader.ReadReveal(declaration, words, ref value);
                break;
            case StylePropertyType.Glitch:
                StyleEffectReader.ReadGlitch(declaration, words, ref value);
                break;
            case StylePropertyType.Ripple:
                StyleEffectReader.ReadRipple(declaration, words, ref value);
                break;
            case StylePropertyType.Transition:
                ReadTransition(declaration, words, ref value);
                break;
            case StylePropertyType.Color:
                value.Color = ReadColor(declaration, words, 0);
                value.HasColor = true;
                break;
            case StylePropertyType.Font:
                value.Data = Unquote(text);
                break;
            case StylePropertyType.FontWeight:
                value.Number = ReadWeight(declaration, One(declaration, words));
                break;
            case StylePropertyType.Column:
            case StylePropertyType.Row:
            case StylePropertyType.ColumnSpan:
            case StylePropertyType.RowSpan:
                value.Number = ReadCount(declaration, One(declaration, words));
                break;
            case StylePropertyType.Opacity:
                value.Number = ReadPart(declaration, One(declaration, words));
                break;
            default:
                value.Number = ReadNumber(declaration, One(declaration, words));
                break;
        }

        return value;
    }

    /// <summary>The words between separators that lie outside brackets and quotes; none of them empty.</summary>
    public static List<string> Split(string text, char separator)
    {
        List<string> words = new List<string>();
        int depth = 0;
        bool isQuoted = false;
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            bool isEnd = i == text.Length;
            if (!isEnd)
            {
                char letter = text[i];
                if (letter == '"')
                {
                    isQuoted = !isQuoted;
                }
                else if (!isQuoted && letter == '(')
                {
                    depth++;
                }
                else if (!isQuoted && letter == ')')
                {
                    depth--;
                }

                bool isSeparator = letter == separator || (separator == ' ' && char.IsWhiteSpace(letter));
                isEnd = isSeparator && !isQuoted && depth <= 0;
            }

            if (isEnd)
            {
                string word = text.Substring(start, i - start).Trim();
                if (word.Length > 0)
                {
                    words.Add(word);
                }

                start = i + 1;
            }
        }

        return words;
    }

    /// <summary>A text without the quotes around it.</summary>
    public static string Unquote(string text)
    {
        if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
        {
            return text.Substring(1, text.Length - 2);
        }

        return text;
    }

    /// <summary>Whether a text is a weight, and which: 400, or regular, medium, semibold or bold.</summary>
    public static bool TryReadWeight(string word, out int weight)
    {
        weight = 0;
        switch (word)
        {
            case "regular":
                weight = 400;
                return true;
            case "medium":
                weight = 500;
                return true;
            case "semibold":
                weight = 600;
                return true;
            case "bold":
                weight = 700;
                return true;
            default:
                return int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out weight) && weight > 0 && weight <= 1000;
        }
    }

    internal static MarkupException Wrong(StyleDeclaration declaration, string problem)
    {
        return new MarkupException(declaration.Path, declaration.Line, declaration.Column, problem);
    }

    internal static MarkupException Wrong(StyleDeclaration declaration, string word, string wanted)
    {
        return Wrong(declaration, "'" + word + "' is no " + declaration.Name + ": " + wanted + ".");
    }

    private static string One(StyleDeclaration declaration, List<string> words)
    {
        if (words.Count != 1)
        {
            string all = string.Join(" ", words);
            throw Wrong(declaration, "'" + all + "' is " + words.Count + " values, and " + declaration.Name + " takes one.");
        }

        return words[0];
    }

    internal static bool TryReadNumber(string word, out float number)
    {
        return float.TryParse(word, NumberStyles.Float, CultureInfo.InvariantCulture, out number)
            && !float.IsNaN(number)
            && !float.IsInfinity(number);
    }

    internal static float ReadNumber(StyleDeclaration declaration, string word)
    {
        float number;
        if (!TryReadNumber(word, out number))
        {
            throw Wrong(declaration, word, "it takes a number");
        }

        return number;
    }

    // 0.5 or 50%.
    private static bool TryReadPart(string word, out float part)
    {
        if (Letters.EndsWith(word, '%'))
        {
            bool isNumber = TryReadNumber(word.Substring(0, word.Length - 1), out part);
            part /= 100;
            return isNumber;
        }

        return TryReadNumber(word, out part);
    }

    internal static float ReadPart(StyleDeclaration declaration, string word)
    {
        float part;
        if (!TryReadPart(word, out part) || part < 0 || part > 1)
        {
            throw Wrong(declaration, word, "it goes from 0 to 1, or from 0% to 100%");
        }

        return part;
    }

    internal static float ReadCount(StyleDeclaration declaration, string word)
    {
        int count;
        if (!int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out count) || count < 1 || count > 1000)
        {
            throw Wrong(declaration, word, "it takes a whole number from 1 up");
        }

        return count;
    }

    private static float ReadWeight(StyleDeclaration declaration, string word)
    {
        int weight;
        if (!TryReadWeight(word, out weight))
        {
            throw Wrong(declaration, word, "it takes a number such as 400, or regular, medium, semibold or bold");
        }

        return weight;
    }

    private static byte ReadSwitch(StyleDeclaration declaration, string word)
    {
        if (word == "true")
        {
            return 1;
        }

        if (word == "false")
        {
            return 0;
        }

        throw Wrong(declaration, word, "it takes true or false");
    }

    // One for both, or across and down.
    private static void ReadSize(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        if (words.Count != 1 && words.Count != 2)
        {
            throw Wrong(declaration, string.Join(" ", words), "it takes one length for both sides, or the width and the height");
        }

        StyleTrack width = ReadTrack(declaration, words[0], true);
        StyleTrack height = ReadTrack(declaration, words[words.Count - 1], true);
        value.Word = (byte)width.Type;
        value.Number = width.Amount;
        value.SecondWord = (byte)height.Type;
        value.Second = height.Amount;
    }

    private static StyleLayoutType ReadLayout(StyleDeclaration declaration, List<string> words)
    {
        string word = One(declaration, words);
        switch (word)
        {
            case "overlay":
                return StyleLayoutType.Overlay;
            case "row":
                return StyleLayoutType.Row;
            case "column":
                return StyleLayoutType.Column;
            case "wrap":
                return StyleLayoutType.Wrap;
            case "grid":
                return StyleLayoutType.Grid;
            default:
                throw Wrong(declaration, word, "it takes overlay, row, column, wrap or grid");
        }
    }

    private static StyleJustifyType ReadJustify(StyleDeclaration declaration, List<string> words)
    {
        string word = One(declaration, words);
        switch (word)
        {
            case "start":
                return StyleJustifyType.Start;
            case "center":
                return StyleJustifyType.Center;
            case "end":
                return StyleJustifyType.End;
            case "between":
                return StyleJustifyType.Between;
            default:
                throw Wrong(declaration, word, "it takes start, center, end or between");
        }
    }

    private static StyleHitsType ReadHits(StyleDeclaration declaration, List<string> words)
    {
        string word = One(declaration, words);
        switch (word)
        {
            case "auto":
                return StyleHitsType.Auto;
            case "all":
                return StyleHitsType.All;
            case "none":
                return StyleHitsType.None;
            default:
                throw Wrong(declaration, word, "it takes auto, all or none");
        }
    }

    private static StyleFitType ReadFit(StyleDeclaration declaration, List<string> words)
    {
        string word = One(declaration, words);
        switch (word)
        {
            case "whole":
                return StyleFitType.Whole;
            case "cover":
                return StyleFitType.Cover;
            case "stretch":
                return StyleFitType.Stretch;
            default:
                throw Wrong(declaration, word, "it takes whole, cover or stretch");
        }
    }

    private static byte ReadLineShape(StyleDeclaration declaration, string word)
    {
        // The numbers of LineEndType and LineJoinType.
        bool isEnds = declaration.Name == "line-ends";
        if (word == "round")
        {
            return 1;
        }

        if (isEnds && word == "flat" || !isEnds && word == "sharp")
        {
            return 0;
        }

        if (isEnds && word == "square" || !isEnds && word == "cut")
        {
            return 2;
        }

        if (isEnds)
        {
            throw Wrong(declaration, word, "it takes flat, round or square");
        }

        throw Wrong(declaration, word, "it takes sharp, round or cut");
    }

    // 120, 50%, fit, fill, or 2fill for twice the share of a fill.
    private static StyleTrack ReadTrack(StyleDeclaration declaration, string word, bool canBeAuto)
    {
        if (word == "fit")
        {
            return new StyleTrack(StyleSizeType.Fit, 0);
        }

        if (word == "auto" && canBeAuto)
        {
            return new StyleTrack(StyleSizeType.Auto, 0);
        }

        float amount;
        if (word.EndsWith("fill", StringComparison.Ordinal))
        {
            string share = word.Substring(0, word.Length - 4);
            if (share.Length == 0)
            {
                return new StyleTrack(StyleSizeType.Fill, 1);
            }

            if (TryReadNumber(share, out amount) && amount > 0)
            {
                return new StyleTrack(StyleSizeType.Fill, amount);
            }
        }
        else if (Letters.EndsWith(word, '%'))
        {
            if (TryReadPart(word, out amount) && amount >= 0)
            {
                return new StyleTrack(StyleSizeType.Percent, amount);
            }
        }
        else if (TryReadNumber(word, out amount) && amount >= 0)
        {
            return new StyleTrack(StyleSizeType.Number, amount);
        }

        throw Wrong(declaration, word, "it takes a length such as 120, a part such as 50%, fit or fill");
    }

    // Tracks one after another; 3 * fill stands for fill fill fill.
    private static StyleTrack[] ReadTracks(StyleDeclaration declaration, List<string> words)
    {
        List<StyleTrack> tracks = new List<StyleTrack>();
        for (int i = 0; i < words.Count; i++)
        {
            int times = 1;
            if (i + 2 < words.Count && words[i + 1] == "*")
            {
                times = (int)ReadCount(declaration, words[i]);
                i += 2;
            }

            StyleTrack track = ReadTrack(declaration, words[i], false);
            for (int time = 0; time < times; time++)
            {
                tracks.Add(track);
            }
        }

        if (tracks.Count == 0)
        {
            throw Wrong(declaration, "'" + declaration.Name + "' names no size.");
        }

        return tracks.ToArray();
    }

    // One for all sides, or down and across, or top, right, bottom, left: the order of CSS.
    private static void ReadSides(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        float[] numbers = new float[words.Count];
        for (int i = 0; i < words.Count; i++)
        {
            numbers[i] = ReadNumber(declaration, words[i]);
        }

        SetSides(declaration, numbers, words.Count, ref value);
    }

    private static void SetSides(StyleDeclaration declaration, float[] numbers, int count, ref StyleValue value)
    {
        value.HasNumbers = true;
        switch (count)
        {
            case 1:
                value.Number = numbers[0];
                value.Second = numbers[0];
                value.Third = numbers[0];
                value.Fourth = numbers[0];
                break;
            case 2:
                value.Second = numbers[0];
                value.Fourth = numbers[0];
                value.Number = numbers[1];
                value.Third = numbers[1];
                break;
            case 4:
                value.Second = numbers[0];
                value.Third = numbers[1];
                value.Fourth = numbers[2];
                value.Number = numbers[3];
                break;
            default:
                throw Wrong(declaration, declaration.Name + " takes one number for all sides, two (up and down, left and right) or four (top, right, bottom, left).");
        }
    }

    private static void ReadPair(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        if (words.Count < 1 || words.Count > 2)
        {
            throw Wrong(declaration, declaration.Name + " takes one number, or two (across, down).");
        }

        float number;
        for (int i = 0; i < words.Count; i++)
        {
            if (!TryReadPart(words[i], out number))
            {
                throw Wrong(declaration, words[i], "it takes one number, or two (across, down)");
            }

            if (i == 0)
            {
                value.Number = number;
            }

            value.Second = number;
        }
    }

    // left, center, right and top, center, bottom: the first word is across unless it can only be down.
    private static void ReadAlign(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        StyleAlignType across = StyleAlignType.Auto;
        StyleAlignType down = StyleAlignType.Auto;
        for (int i = 0; i < words.Count; i++)
        {
            switch (words[i])
            {
                case "left":
                    across = StyleAlignType.Start;
                    break;
                case "right":
                    across = StyleAlignType.End;
                    break;
                case "top":
                    down = StyleAlignType.Start;
                    break;
                case "bottom":
                    down = StyleAlignType.End;
                    break;
                case "center":
                case "stretch":
                    StyleAlignType both = StyleAlignType.Center;
                    if (words[i] == "stretch")
                    {
                        both = StyleAlignType.Stretch;
                    }

                    bool isAcross = i == 0;
                    if (words.Count == 1 || isAcross)
                    {
                        across = both;
                    }

                    if (words.Count == 1 || !isAcross)
                    {
                        down = both;
                    }

                    break;
                default:
                    throw Wrong(declaration, words[i], "it takes left, center, right or stretch, then top, center, bottom or stretch");
            }
        }

        if (words.Count > 2)
        {
            throw Wrong(declaration, declaration.Name + " takes one word, or two (across, down).");
        }

        value.Word = (byte)across;
        value.SecondWord = (byte)down;
    }

    // round 4, cut 14 0, or with a number for each corner: top left, top right, bottom right, bottom left.
    private static void ReadCorners(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        value.HasNumbers = true;
        if (words.Count == 1 && words[0] == "none")
        {
            return;
        }

        float sign = 1;
        if (words.Count > 0 && words[0] == "cut")
        {
            sign = -1;
        }
        else if (words.Count == 0 || words[0] != "round")
        {
            throw Wrong(declaration, string.Join(" ", words), "it takes none, round 4 or cut 14, with one number or four (top left, top right, bottom right, bottom left)");
        }

        int count = words.Count - 1;
        if (count != 1 && count != 2 && count != 4)
        {
            throw Wrong(declaration, "corners takes one number after " + words[0] + ", two (one corner and the one across from it, the others), or four (top left, top right, bottom right, bottom left).");
        }

        float[] numbers = new float[4];
        for (int i = 0; i < 4; i++)
        {
            string word = words[1 + (i % count)];
            numbers[i] = ReadNumber(declaration, word) * sign;
        }

        value.Number = numbers[0];
        value.Second = numbers[1];
        value.Third = numbers[2];
        value.Fourth = numbers[3];
    }

    // 1 $tint, 0 0 0 2 $accent, $tint alone, or none.
    private static void ReadLine(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        if (words.Count == 1 && words[0] == "none")
        {
            value.HasNumbers = true;
            return;
        }

        float[] numbers = new float[4];
        int count = 0;
        float number;
        while (count < words.Count && count < 4 && TryReadNumber(words[count], out number))
        {
            numbers[count] = number;
            count++;
        }

        if (count > 0)
        {
            SetSides(declaration, numbers, count, ref value);
        }

        if (count < words.Count)
        {
            ReadColorOrText(declaration, words, count, ref value);
        }
    }

    // 0.12s, then ease or even, after 0.1s for what it waits, and each 0.03s for what each item of a list waits more than the one before.
    private static void ReadTransition(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        const string Wanted = "it takes the seconds it lasts, 0.12s, how it moves, ease or even, and what it waits, after 0.1s or each 0.03s; or none";
        if (words.Count == 1 && words[0] == "none")
        {
            return;
        }

        if (!TryReadSeconds(words[0], out value.Number))
        {
            throw Wrong(declaration, string.Join(" ", words), Wanted);
        }

        for (int i = 1; i < words.Count; i++)
        {
            bool isRead = words[i] == "ease" || words[i] == "even";
            if (words[i] == "even")
            {
                value.Word = 1;
            }
            else if (words[i] == "after" && i + 1 < words.Count)
            {
                i++;
                isRead = TryReadSeconds(words[i], out value.Second);
            }
            else if (words[i] == "each" && i + 1 < words.Count)
            {
                i++;
                isRead = TryReadSeconds(words[i], out value.Third);
            }

            if (!isRead)
            {
                throw Wrong(declaration, string.Join(" ", words), Wanted);
            }
        }
    }

    /// <summary>A time such as 0.2s in seconds; false when it is none.</summary>
    public static bool TryReadSeconds(string word, out float seconds)
    {
        seconds = 0;
        return Letters.EndsWith(word, 's') && TryReadNumber(word.Substring(0, word.Length - 1), out seconds) && seconds >= 0;
    }

    // A colour and the parts it is faded by, #FFFFFF 62%, from a word to the last.
    // A colour, or "text" for that of the words around, each with how solid it is after it.
    internal static void ReadColorOrText(StyleDeclaration declaration, List<string> words, int from, ref StyleValue value)
    {
        if (words[from] == "text")
        {
            value.IsOfText = true;
            words[from] = "white";
        }

        value.Color = ReadColor(declaration, words, from);
        value.HasColor = true;
    }

    internal static uint ReadColor(StyleDeclaration declaration, List<string> words, int from)
    {
        uint color;
        if (from >= words.Count || !TryReadColor(words[from], out color))
        {
            string all = string.Join(" ", words);
            throw Wrong(declaration, all, "it takes a colour, #RRGGBB, #RRGGBBAA, white, black or clear, and how solid it is, 62%");
        }

        for (int i = from + 1; i < words.Count; i++)
        {
            float part;
            if (!Letters.EndsWith(words[i], '%') || !TryReadPart(words[i], out part) || part < 0 || part > 1)
            {
                throw Wrong(declaration, "'" + words[i] + "' is not how solid the colour is, which is written 62%.");
            }

            uint alpha = (uint)Math.Round((color >> 24) * part);
            color = (color & 0x00FFFFFF) | (alpha << 24);
        }

        return color;
    }

    private static bool TryReadColor(string word, out uint color)
    {
        color = 0;
        switch (word)
        {
            case "white":
                color = 0xFFFFFFFF;
                return true;
            case "black":
                color = Opaque;
                return true;
            case "clear":
                return true;
        }

        int digits = word.Length - 1;
        if (word.Length == 0 || word[0] != '#' || (digits != 3 && digits != 6 && digits != 8))
        {
            return false;
        }

        uint written;
        string code = word.Substring(1);
        if (!uint.TryParse(code, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out written))
        {
            return false;
        }

        if (digits == 3)
        {
            uint red = ((written >> 8) & 15) * 17;
            uint green = ((written >> 4) & 15) * 17;
            uint blue = (written & 15) * 17;
            color = red | (green << 8) | (blue << 16) | Opaque;
            return true;
        }

        uint alpha = 255;
        if (digits == 8)
        {
            alpha = written & 255;
            written >>= 8;
        }

        color = ((written >> 16) & 255) | (written & 0xFF00) | ((written & 255) << 16) | (alpha << 24);
        return true;
    }

    private static void ReadFill(StyleDeclaration declaration, List<string> words, ref StyleValue value)
    {
        if (words.Count == 1)
        {
            string word = words[0];
            if (word == "none")
            {
                value.HasColor = true;
                return;
            }

            int open = word.IndexOf('(');
            if (open > 0 && Letters.EndsWith(word, ')'))
            {
                string function = word.Substring(0, open);
                List<string> arguments = Split(word.Substring(open + 1, word.Length - open - 2), ',');
                switch (function)
                {
                    case "linear":
                    case "radial":
                        value.Data = ReadGradient(declaration, arguments, function == "radial");
                        return;
                    case "picture":
                        value.Data = ReadPicture(declaration, arguments);
                        return;
                }

                value.Data = StyleEffectReader.ReadPattern(declaration, function, arguments);
                if (value.Data != null)
                {
                    return;
                }
            }
        }

        ReadColorOrText(declaration, words, 0, ref value);
    }

    // linear(90, #000000, #00000000 60%): the way it runs in degrees, 0 to the right and 90 down, then its colours and where they lie.
    // radial(0.5 0.5, 0.4 0.3, #000000, #00000000): its middle, how far it reaches across and down, then its colours.
    private static StyleGradient ReadGradient(StyleDeclaration declaration, List<string> arguments, bool isRound)
    {
        int first = 1;
        if (isRound)
        {
            first = 2;
        }

        int count = arguments.Count - first;
        if (count < 2 || count > StyleGradient.MostColors)
        {
            throw Wrong(declaration, "a gradient takes two to four colours: linear(90, #000000, #00000000) or radial(0.5 0.5, 0.4 0.3, #000000, #00000000).");
        }

        StyleGradient gradient = new StyleGradient();
        gradient.IsRound = isRound;
        if (isRound)
        {
            StyleValue middle = default;
            ReadPair(declaration, Split(arguments[0], ' '), ref middle);
            StyleValue reach = default;
            ReadPair(declaration, Split(arguments[1], ' '), ref reach);
            gradient.StartX = middle.Number;
            gradient.StartY = middle.Second;
            gradient.EndX = reach.Number;
            gradient.EndY = reach.Second;
        }
        else
        {
            // Through the middle of the box, to where the last corner lies that way.
            double angle = ReadNumber(declaration, arguments[0]) * Math.PI / 180;
            double x = Math.Cos(angle);
            double y = Math.Sin(angle);
            double reach = (Math.Abs(x) + Math.Abs(y)) / 2;
            gradient.StartX = (float)(0.5 - (x * reach));
            gradient.StartY = (float)(0.5 - (y * reach));
            gradient.EndX = (float)(0.5 + (x * reach));
            gradient.EndY = (float)(0.5 + (y * reach));
        }

        for (int i = 0; i < count; i++)
        {
            List<string> words = Split(arguments[first + i], ' ');
            float stop = (float)i / (count - 1);
            int last = words.Count - 1;

            // "at 60%" says where the colour lies; without it they lie evenly.
            if (last >= 2 && words[last - 1] == "at")
            {
                stop = ReadPart(declaration, words[last]);
                words.RemoveRange(last - 1, 2);
            }

            gradient.Colors[i] = ReadColor(declaration, words, 0);
            gradient.Stops[i] = stop;
        }

        for (int i = count; i < StyleGradient.MostColors; i++)
        {
            gradient.Colors[i] = gradient.Colors[count - 1];
            gradient.Stops[i] = 1;
        }

        return gradient;
    }

    // picture("Images/MapGrid.png", tile 128 128, 50%).
    private static StylePicture ReadPicture(StyleDeclaration declaration, List<string> arguments)
    {
        if (arguments.Count == 0)
        {
            throw Wrong(declaration, "picture() names no file; it is written picture(\"Images/Grid.png\", tile 128, 50%).");
        }

        StylePicture picture = new StylePicture(Unquote(arguments[0]));
        for (int i = 1; i < arguments.Count; i++)
        {
            List<string> words = Split(arguments[i], ' ');
            if (words[0] == "tile" && words.Count > 1)
            {
                words.RemoveAt(0);
                StyleValue size = default;
                ReadPair(declaration, words, ref size);
                picture.TileWidth = size.Number;
                picture.TileHeight = size.Second;
            }
            else
            {
                picture.Opacity = ReadPart(declaration, One(declaration, words));
            }
        }

        return picture;
    }
}
