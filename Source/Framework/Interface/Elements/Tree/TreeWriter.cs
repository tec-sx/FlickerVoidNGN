using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tree;

/// <summary>Writes what the views show, an element a line, set in as deep as it lies: its tag, where it lies in the one around it and how large it is, and its words.</summary>
internal static class TreeWriter
{
    public static void Write(ElementTree tree, int node, int depth, StringBuilder text)
    {
        if (!tree.IsShown(node))
        {
            return;
        }

        PlanNode plan = tree.Plans[node];
        text.Append(' ', depth * 2);
        text.Append(plan.Template.Element.Name);
        for (int i = 0; i < plan.Template.Classes.Count; i++)
        {
            text.Append('.');
            text.Append(plan.Template.Classes[i]);
        }

        Vector2 place = tree.Positions[node] + tree.Styles.Looks[tree.StyleOf[node]].Offset;
        Write(place.X, text);
        Write(place.Y, text);
        Write(tree.Sizes[node].X, text);
        Write(tree.Sizes[node].Y, text);
        if (plan.Type == ElementType.Text)
        {
            ReadOnlySpan<char> letters = tree.Texts.GetLetters(tree.Rows[node]);
            text.Append(" \"");
            text.Append(letters);
            text.Append('"');
        }

        text.Append('\n');
        for (int child = tree.Firsts[node]; child != ElementTree.None; child = tree.Nexts[child])
        {
            Write(tree, child, depth + 1, text);
        }
    }

    private static void Write(float number, StringBuilder text)
    {
        text.Append(' ');
        text.Append(number.ToString("0.##", CultureInfo.InvariantCulture));
    }
}
