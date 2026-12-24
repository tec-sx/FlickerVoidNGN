using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Templates;

/// <summary>A view used as an element of another: the tag that uses it, what that gives it, and where it stands.</summary>
internal sealed class ComponentUse
{
    /// <summary>The tag that uses it.</summary>
    public readonly MarkupElement Element;

    /// <summary>The file it is written in, and that file's one element.</summary>
    public readonly string Path;
    public readonly MarkupElement Root;

    /// <summary>The style beside its file, or null.</summary>
    public readonly StyleBook? Book;

    /// <summary>The scope where it is used, which what lies in its tag reads.</summary>
    public readonly int Scope;

    /// <summary>The component whose file uses it, or null for the view itself.</summary>
    public readonly ComponentUse? Outer;

    /// <summary>What its file asks for, <c>{$label}</c>.</summary>
    public readonly HashSet<string> Parameters = new HashSet<string>(StringComparer.Ordinal);

    public readonly Dictionary<string, ReadAttribute> Arguments = new Dictionary<string, ReadAttribute>(StringComparer.Ordinal);

    public ComponentUse(MarkupElement element, string path, MarkupElement root, StyleBook? book, int scope, ComponentUse? outer)
    {
        Element = element;
        Path = path;
        Root = root;
        Book = book;
        Scope = scope;
        Outer = outer;
        FindParameters(root);
    }

    private void FindParameters(MarkupElement element)
    {
        for (int i = 0; i < element.Attributes.Count; i++)
        {
            List<BindingPart> parts = BindingReader.Read(element.Attributes[i]);
            for (int part = 0; part < parts.Count; part++)
            {
                string? parameter = parts[part].Parameter;
                if (parameter != null)
                {
                    Parameters.Add(parameter);
                }
            }
        }

        for (int i = 0; i < element.Children.Count; i++)
        {
            FindParameters(element.Children[i]);
        }
    }
}
