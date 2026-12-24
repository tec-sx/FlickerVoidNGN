using System;
using System.Collections.Generic;
using System.Text;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>The rules of one or more style files in order, those they use first, with every value read and every variable put in.</summary>
public sealed class StyleBook
{
    private const int MostTurns = 16;

    public readonly List<StyleRule> Rules = new List<StyleRule>();

    /// <summary>What each rule says, beside the rules.</summary>
    public readonly List<StyleValue[]> Values = new List<StyleValue[]>();

    public readonly List<StyleFont> Fonts = new List<StyleFont>();
    public readonly List<StyleDeclaration> Icons = new List<StyleDeclaration>();

    private readonly List<string> _files = new List<string>();
    private readonly StyleBook? _theme;
    private readonly Dictionary<string, StyleDeclaration> _variables = new Dictionary<string, StyleDeclaration>(StringComparer.Ordinal);

    internal StyleBook(ViewFiles files, List<string> paths, StyleBook? theme)
    {
        _theme = theme;
        List<StyleSheet> sheets = new List<StyleSheet>();
        for (int i = 0; i < paths.Count; i++)
        {
            AddSheet(files, paths[i], null, sheets);
        }

        // The variables of all of them first, as a later file may change what an earlier one's rules say.
        for (int i = 0; i < sheets.Count; i++)
        {
            List<StyleDeclaration> variables = sheets[i].Variables;
            for (int variable = 0; variable < variables.Count; variable++)
            {
                _variables[variables[variable].Name] = variables[variable];
            }

            Fonts.AddRange(sheets[i].Fonts);
            Icons.AddRange(sheets[i].Icons);
        }

        for (int i = 0; i < sheets.Count; i++)
        {
            ReadRules(sheets[i]);
        }
    }

    /// <summary>What a declaration says, its variables put in.</summary>
    public StyleValue Read(StyleDeclaration declaration)
    {
        string text = Fill(declaration, declaration.Value, 0);
        return StyleValueReader.Read(declaration, text);
    }

    private void AddSheet(ViewFiles files, string path, StyleDeclaration? asked, List<StyleSheet> sheets)
    {
        if (_files.Contains(path))
        {
            return;
        }

        _files.Add(path);
        StyleSheet sheet = files.GetSheet(path, asked);
        for (int i = 0; i < sheet.Uses.Count; i++)
        {
            StyleDeclaration use = sheet.Uses[i];
            AddSheet(files, use.Value, use, sheets);
        }

        sheets.Add(sheet);
    }

    private void ReadRules(StyleSheet sheet)
    {
        // Rules of one list of selectors share their declarations, which are read once.
        List<StyleDeclaration>? last = null;
        StyleValue[] values = Array.Empty<StyleValue>();
        int first = Rules.Count;
        for (int i = 0; i < sheet.Rules.Count; i++)
        {
            StyleRule rule = sheet.Rules[i];
            List<StyleDeclaration> declarations = rule.Declarations;
            if (declarations.Count == 0)
            {
                continue;
            }

            if (!ReferenceEquals(declarations, last))
            {
                values = new StyleValue[declarations.Count];
                for (int index = 0; index < values.Length; index++)
                {
                    values[index] = Read(declarations[index]);
                    CheckNew(rule, declarations[index], values[index].Property);
                }

                last = declarations;
            }

            Rules.Add(rule);
            Values.Add(values);
        }

        StyleOrder.Check(Rules, Values, first);
    }

    // What is new is met as it is drawn, when all have their places.
    private static void CheckNew(StyleRule rule, StyleDeclaration declaration, StylePropertyType property)
    {
        if (StyleProperties.IsLook(property))
        {
            return;
        }

        for (int i = 0; i < rule.Way.Length; i++)
        {
            if ((rule.Way[i].States & ElementStates.New) != 0)
            {
                throw new MarkupException(declaration.Path, declaration.Line, declaration.Column, ":new says how an element is drawn at first, which '" + declaration.Name + "' is no part of; x, y, scale, opacity, reveal and the colours are.");
            }
        }
    }

    private StyleDeclaration? FindVariable(string name)
    {
        StyleDeclaration? variable;
        if (_variables.TryGetValue(name, out variable))
        {
            return variable;
        }

        if (_theme != null)
        {
            return _theme.FindVariable(name);
        }

        return null;
    }

    private string Fill(StyleDeclaration declaration, string text, int turn)
    {
        int dollar = text.IndexOf('$');
        if (dollar < 0)
        {
            return text;
        }

        if (turn > MostTurns)
        {
            throw new MarkupException(declaration.Path, declaration.Line, declaration.Column, "the variables of '" + declaration.Value + "' name each other in a ring.");
        }

        StringBuilder filled = new StringBuilder();
        int at = 0;
        while (dollar >= 0)
        {
            filled.Append(text, at, dollar - at);
            int end = dollar + 1;
            while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '-' || text[end] == '_'))
            {
                end++;
            }

            string name = text.Substring(dollar + 1, end - dollar - 1);
            StyleDeclaration? variable = FindVariable(name);
            if (variable == null)
            {
                throw new MarkupException(declaration.Path, declaration.Line, declaration.Column, "there is no variable '$" + name + "'.");
            }

            string value = Fill(declaration, variable.Value, turn + 1);
            filled.Append(value);
            at = end;
            dollar = text.IndexOf('$', at);
        }

        filled.Append(text, at, text.Length - at);
        return filled.ToString();
    }
}
