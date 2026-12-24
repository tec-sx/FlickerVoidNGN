using System;
using System.Collections.Generic;
using System.Text;

namespace Straylight.Framework.Elements.Markup;

/// <summary>Reads an attribute's value into its words and the values between braces, such as <c>{Quantity} / {Limit}</c>.</summary>
public static class BindingReader
{
    /// <summary>The value's parts in order; a brace meant as itself is written twice.</summary>
    public static List<BindingPart> Read(MarkupAttribute attribute)
    {
        string text = attribute.Value;
        List<BindingPart> parts = new List<BindingPart>();
        StringBuilder words = new StringBuilder();
        int at = 0;
        int wordsStart = 0;
        while (at < text.Length)
        {
            char letter = text[at];
            bool isDoubled = at + 1 < text.Length && text[at + 1] == letter;
            if ((letter == '{' || letter == '}') && isDoubled)
            {
                words.Append(letter);
                at += 2;
                continue;
            }

            if (letter == '}')
            {
                throw new MarkupException(attribute, "a '}' closes nothing; one meant as itself is written '}}'.");
            }

            if (letter != '{')
            {
                words.Append(letter);
                at++;
                continue;
            }

            int end = text.IndexOf('}', at);
            if (end < 0)
            {
                throw new MarkupException(attribute, "a '{' is never closed; one meant as itself is written '{{'.");
            }

            if (words.Length > 0)
            {
                BindingPart before = new BindingPart(words.ToString(), wordsStart);
                parts.Add(before);
                words.Clear();
            }

            string inside = text.Substring(at + 1, end - at - 1);
            BindingPart part = ReadBinding(attribute, inside, at);
            parts.Add(part);
            at = end + 1;
            wordsStart = at;
        }

        if (words.Length > 0 || parts.Count == 0)
        {
            BindingPart last = new BindingPart(words.ToString(), wordsStart);
            parts.Add(last);
        }

        return parts;
    }

    private static BindingPart ReadBinding(MarkupAttribute attribute, string inside, int start)
    {
        string rest = inside.Trim();
        BindingTestType test = BindingTestType.None;
        string? compared = null;
        string? format = null;
        if (Letters.BeginsWith(rest, '!'))
        {
            test = BindingTestType.IsEmpty;
            rest = rest.Substring(1).TrimStart();
        }

        int equal = rest.IndexOf("==", StringComparison.Ordinal);
        int other = rest.IndexOf("!=", StringComparison.Ordinal);
        int colon = rest.IndexOf(':');
        if (equal > 0 || other > 0)
        {
            if (test != BindingTestType.None)
            {
                throw new MarkupException(attribute, "'{" + inside + "}' asks two things at once.");
            }

            test = BindingTestType.IsEqual;
            int at = equal;
            if (equal <= 0)
            {
                test = BindingTestType.IsOther;
                at = other;
            }

            compared = rest.Substring(at + 2).Trim();
            rest = rest.Substring(0, at).TrimEnd();
            if (compared.Length == 0)
            {
                throw new MarkupException(attribute, "'{" + inside + "}' compares with nothing.");
            }
        }
        else if (colon > 0)
        {
            format = rest.Substring(colon + 1).Trim();
            rest = rest.Substring(0, colon).TrimEnd();
        }

        int outward = 0;
        while (Letters.BeginsWith(rest, '^'))
        {
            outward++;
            rest = rest.Substring(1);
        }

        string? parameter = null;
        if (Letters.BeginsWith(rest, '$'))
        {
            int dot = rest.IndexOf('.');
            if (dot < 0)
            {
                dot = rest.Length;
            }

            parameter = rest.Substring(1, dot - 1);
            CheckName(attribute, inside, parameter);
            rest = rest.Substring(Math.Min(dot + 1, rest.Length));
            if (rest.Length == 0)
            {
                rest = ".";
            }
        }

        if (rest == ".")
        {
            return new BindingPart(Array.Empty<string>(), parameter, outward, test, compared, format, start);
        }

        string[] names = rest.Split('.');
        for (int i = 0; i < names.Length; i++)
        {
            CheckName(attribute, inside, names[i]);
        }

        return new BindingPart(names, parameter, outward, test, compared, format, start);
    }

    private static void CheckName(MarkupAttribute attribute, string inside, string name)
    {
        bool isName = name.Length > 0 && (char.IsLetter(name[0]) || name[0] == '_');
        for (int i = 1; i < name.Length && isName; i++)
        {
            char letter = name[i];
            isName = char.IsLetterOrDigit(letter) || letter == '_' || letter == '-';
        }

        if (!isName)
        {
            throw new MarkupException(attribute, "'{" + inside + "}' names no value; it is written {Name}, {Item.Name} or {!IsLocked}.");
        }
    }
}
