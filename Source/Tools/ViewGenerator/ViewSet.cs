using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Tools.ViewGenerator;

/// <summary>A project's views made ready as the game does it, and what is wrong with their files.</summary>
internal sealed class ViewSet
{
    public readonly CompilerFiles Files;
    public readonly List<ViewTemplate> Templates = new List<ViewTemplate>();
    public readonly List<MarkupException> Problems = new List<MarkupException>();

    private readonly HashSet<string> _used = new HashSet<string>(StringComparer.Ordinal);

    public ViewSet(List<AdditionalText> files, CancellationToken cancellation)
    {
        Files = new CompilerFiles(files, cancellation);
        List<string> read = new List<string>();
        List<string> views = Files.GetViews();
        for (int i = 0; i < views.Count; i++)
        {
            if (Read(views[i]))
            {
                read.Add(views[i]);
            }
        }

        for (int i = 0; i < read.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();

            // What a component says of the slider it lies in, and what it is given, is right or wrong only where it is used.
            MarkupElement view = Files.GetView(read[i]);
            if (view.Find("model") != null || (!_used.Contains(read[i]) && !AsksForMore(view)))
            {
                Build(read[i]);
            }
        }
    }

    private static bool AsksForMore(MarkupElement element)
    {
        if (element.Name == "Slot")
        {
            return true;
        }

        for (int i = 0; i < element.Attributes.Count; i++)
        {
            string value = element.Attributes[i].Value;
            if (value.Contains("{$") || value.Contains("{!$"))
            {
                return true;
            }
        }

        for (int i = 0; i < element.Children.Count; i++)
        {
            if (AsksForMore(element.Children[i]))
            {
                return true;
            }
        }

        return false;
    }

    // Reads the view and the style beside it alone; false when one is wrong.
    private bool Read(string path)
    {
        try
        {
            MarkupElement view = Files.GetView(path);
            Files.FindBook(path);
            FindUsed(view);
            return true;
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong);
            return false;
        }
    }

    private void FindUsed(MarkupElement element)
    {
        ElementType type;
        StyleLayoutType layout;
        if (!ElementNames.TryFind(element.Name, out type, out layout))
        {
            string? used = Files.FindView(element);
            if (used != null)
            {
                _used.Add(used);
            }
        }

        for (int i = 0; i < element.Children.Count; i++)
        {
            FindUsed(element.Children[i]);
        }
    }

    private void Build(string path)
    {
        try
        {
            ViewTemplate template = TemplateBuilder.Build(Files, path);
            Templates.Add(template);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong);
        }
    }
}
