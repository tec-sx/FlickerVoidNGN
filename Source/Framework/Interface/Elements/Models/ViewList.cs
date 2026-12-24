using System;
using System.Collections.Generic;

namespace Straylight.Framework.Elements.Models;

/// <summary>Reads a list a view model has: of view models, or of texts.</summary>
internal static class ViewList
{
    public static int GetCount(object? list)
    {
        IReadOnlyList<ViewModel>? models = list as IReadOnlyList<ViewModel>;
        if (models != null)
        {
            return models.Count;
        }

        IReadOnlyList<string>? texts = list as IReadOnlyList<string>;
        if (texts != null)
        {
            return texts.Count;
        }

        return 0;
    }

    /// <summary>The model or the text at a place of a list.</summary>
    public static object? GetItem(object list, int index)
    {
        IReadOnlyList<ViewModel>? models = list as IReadOnlyList<ViewModel>;
        if (models != null)
        {
            return models[index];
        }

        IReadOnlyList<string> texts = (IReadOnlyList<string>)list;
        return texts[index];
    }

    /// <summary>Whether two items are the same model or the same words.</summary>
    public static bool IsSame(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        string? text = left as string;
        return text != null && string.Equals(right as string, text, StringComparison.Ordinal);
    }
}
