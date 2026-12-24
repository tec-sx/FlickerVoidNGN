using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Styles;

/// <summary>
/// Reads a style's file: variables, and rules that may lie inside each other. A rule inside another speaks of what lies in the outer
/// one's elements; one that begins with a colon or an ampersand speaks of the outer one's elements themselves.
/// </summary>
public sealed class StyleReader
{
    private readonly string _text;
    private readonly StyleSheet _sheet;
    private int _at;
    private int _line = 1;
    private int _lineStart;

    private StyleReader(string text, string path)
    {
        _text = text;
        _sheet = new StyleSheet(path);
    }

    /// <summary>What a file says; what is wrong in it is thrown as a <see cref="MarkupException"/>.</summary>
    public static StyleSheet Read(string text, string path)
    {
        StyleReader reader = new StyleReader(text, path);
        reader.ReadFile();
        return reader._sheet;
    }

    /// <summary>The state a word after a colon names, or none.</summary>
    public static ElementStates FindState(string name)
    {
        switch (name)
        {
            case "hover":
                return ElementStates.Hover;
            case "focus":
                return ElementStates.Focus;
            case "focus-within":
                return ElementStates.FocusWithin;
            case "pressed":
                return ElementStates.Pressed;
            case "checked":
                return ElementStates.Checked;
            case "disabled":
                return ElementStates.Disabled;
            case "new":
                return ElementStates.New;
            default:
                return ElementStates.None;
        }
    }

    private void ReadFile()
    {
        SkipSpace();
        while (_at < _text.Length)
        {
            int line = _line;
            int column = _at - _lineStart + 1;
            char end;
            string words = ReadWords(out end);
            if (end == '{')
            {
                List<StylePart[]> ways = ReadWays(words, line, column, null);
                ReadRule(ways, line);
            }
            else if (end == '}')
            {
                throw new MarkupException(_sheet.Path, _line, _at - _lineStart, "a '}' closes nothing.");
            }
            else if (words.StartsWith("use ", StringComparison.Ordinal))
            {
                string used = StyleValueReader.Unquote(words.Substring(4).Trim());
                StyleDeclaration use = new StyleDeclaration(_sheet.Path, "use", used, line, column);
                _sheet.Uses.Add(use);
            }
            else if (words.StartsWith("icons ", StringComparison.Ordinal))
            {
                string file = StyleValueReader.Unquote(words.Substring(6).Trim());
                StyleDeclaration icons = new StyleDeclaration(_sheet.Path, "icons", file, line, column);
                _sheet.Icons.Add(icons);
            }
            else if (words.StartsWith("font ", StringComparison.Ordinal))
            {
                ReadFont(words, line, column);
            }
            else if (Letters.BeginsWith(words, '$'))
            {
                StyleDeclaration variable = ReadDeclaration(words.Substring(1), line, column);
                _sheet.Variables.Add(variable);
            }
            else if (words.Length > 0)
            {
                throw new MarkupException(_sheet.Path, line, column, "'" + words + "' belongs in a rule; only variables ($name: value;), use, font and icons stand alone.");
            }

            SkipSpace();
        }
    }

    private void ReadFont(string words, int line, int column)
    {
        StyleDeclaration declaration = new StyleDeclaration(_sheet.Path, "font", words.Substring(5).Trim(), line, column);
        List<string> parts = StyleValueReader.Split(declaration.Value, ' ');
        int weight;
        if (parts.Count != 3 || !StyleValueReader.TryReadWeight(parts[1], out weight))
        {
            throw new MarkupException(_sheet.Path, line, column, "a font is brought by its name, its weight and its file: font Rajdhani 600 \"Fonts/Rajdhani-SemiBold.ttf\";");
        }

        string family = StyleValueReader.Unquote(parts[0]);
        string file = StyleValueReader.Unquote(parts[2]);
        StyleFont font = new StyleFont(declaration, family, weight, file);
        _sheet.Fonts.Add(font);
    }

    // From after the opening brace to the closing one.
    private void ReadRule(List<StylePart[]> ways, int startLine)
    {
        List<StyleDeclaration> declarations = new List<StyleDeclaration>();
        AddRules(ways, declarations, startLine);
        while (true)
        {
            SkipSpace();
            if (_at >= _text.Length)
            {
                throw new MarkupException(_sheet.Path, startLine, 1, "this rule's '{' is never closed.");
            }

            int line = _line;
            int column = _at - _lineStart + 1;
            char end;
            string words = ReadWords(out end);
            if (end == '{')
            {
                List<StylePart[]> inner = ReadWays(words, line, column, ways);
                ReadRule(inner, line);

                // What follows is said after the inner rule, so it has the last word over it.
                declarations = new List<StyleDeclaration>();
                AddRules(ways, declarations, line);
                continue;
            }

            if (words.Length > 0)
            {
                StyleDeclaration declaration = ReadDeclaration(words, line, column);
                declarations.Add(declaration);
            }

            if (end == '}')
            {
                return;
            }
        }
    }

    private void AddRules(List<StylePart[]> ways, List<StyleDeclaration> declarations, int line)
    {
        for (int i = 0; i < ways.Count; i++)
        {
            StyleRule rule = new StyleRule(_sheet.Path, line, ways[i], declarations);
            _sheet.Rules.Add(rule);
        }
    }

    private StyleDeclaration ReadDeclaration(string words, int line, int column)
    {
        int colon = words.IndexOf(':');
        if (colon <= 0)
        {
            throw new MarkupException(_sheet.Path, line, column, "'" + words + "' has no value; a property is written name: value;");
        }

        string name = words.Substring(0, colon).Trim();
        string value = words.Substring(colon + 1).Trim();
        if (value.Length == 0)
        {
            throw new MarkupException(_sheet.Path, line, column, "'" + name + "' has no value.");
        }

        return new StyleDeclaration(_sheet.Path, name, value, line, column);
    }

    // The ways a list of selectors names, each after every way of the rule around it.
    private List<StylePart[]> ReadWays(string words, int line, int column, List<StylePart[]>? around)
    {
        List<StylePart[]> ways = new List<StylePart[]>();
        string[] selectors = words.Split(',');
        for (int i = 0; i < selectors.Length; i++)
        {
            string selector = selectors[i].Trim();
            if (selector.Length == 0)
            {
                throw new MarkupException(_sheet.Path, line, column, "a rule's '{' follows no element, class or state.");
            }

            bool isSame = selector[0] == ':' || selector[0] == '&';
            if (isSame && around == null)
            {
                throw new MarkupException(_sheet.Path, line, column, "'" + selector + "' speaks of the rule around it, and there is none.");
            }

            string[] steps = selector.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int outerCount = 1;
            if (around != null)
            {
                outerCount = around.Count;
            }

            for (int outer = 0; outer < outerCount; outer++)
            {
                List<StylePart> way = new List<StylePart>();
                if (around != null)
                {
                    way.AddRange(around[outer]);
                }

                for (int step = 0; step < steps.Length; step++)
                {
                    if (step == 0 && isSame)
                    {
                        int last = way.Count - 1;
                        StylePart same = way[last].Copy();
                        ReadStep(steps[step].TrimStart('&'), same, line, column);
                        way[last] = same;
                        continue;
                    }

                    StylePart part = new StylePart();
                    ReadStep(steps[step], part, line, column);
                    way.Add(part);
                }

                ways.Add(way.ToArray());
            }
        }

        return ways;
    }

    // Such as Button.quiet:focus.
    private void ReadStep(string words, StylePart part, int line, int column)
    {
        int at = 0;
        while (at < words.Length)
        {
            char kind = words[at];
            int start = at;
            if (kind == '.' || kind == ':')
            {
                start++;
            }

            int end = start;
            while (end < words.Length && (char.IsLetterOrDigit(words[end]) || words[end] == '-' || words[end] == '_'))
            {
                end++;
            }

            string name = words.Substring(start, end - start);
            if (name.Length == 0)
            {
                throw new MarkupException(_sheet.Path, line, column, "'" + words + "' is no element (Button), class (.quiet) or state (:focus).");
            }

            if (kind == '.')
            {
                part.Classes.Add(name);
            }
            else if (kind == ':')
            {
                ElementStates state = FindState(name);
                if (state == ElementStates.None)
                {
                    throw new MarkupException(
                        _sheet.Path,
                        line,
                        column,
                        "there is no state ':" + name + "'; there are :hover, :focus, :focus-within, :pressed, :checked and :disabled.");
                }

                part.States |= state;
            }
            else
            {
                part.Element = name;
            }

            at = end;
        }
    }

    // Up to the next brace or semicolon outside brackets and quotes, which is passed; the end of the file counts as a semicolon.
    private string ReadWords(out char end)
    {
        int start = _at;
        int depth = 0;
        bool isQuoted = false;
        while (_at < _text.Length)
        {
            char letter = _text[_at];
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
            else if (!isQuoted && depth <= 0 && (letter == '{' || letter == '}' || letter == ';'))
            {
                string words = _text.Substring(start, _at - start).Trim();
                _at++;
                end = letter;
                return words;
            }
            else if (letter == '\n')
            {
                _line++;
                _lineStart = _at + 1;
            }

            _at++;
        }

        end = ';';
        return _text.Substring(start).Trim();
    }

    private void SkipSpace()
    {
        while (_at < _text.Length)
        {
            char letter = _text[_at];
            if (letter == '\n')
            {
                _line++;
                _lineStart = _at + 1;
                _at++;
            }
            else if (char.IsWhiteSpace(letter))
            {
                _at++;
            }
            else if (letter == '/' && _at + 1 < _text.Length && _text[_at + 1] == '*')
            {
                SkipComment();
            }
            else
            {
                return;
            }
        }
    }

    private void SkipComment()
    {
        int line = _line;
        int column = _at - _lineStart + 1;
        int end = _text.IndexOf("*/", _at + 2, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new MarkupException(_sheet.Path, line, column, "this comment is never closed.");
        }

        while (_at < end + 2)
        {
            if (_text[_at] == '\n')
            {
                _line++;
                _lineStart = _at + 1;
            }

            _at++;
        }
    }
}
