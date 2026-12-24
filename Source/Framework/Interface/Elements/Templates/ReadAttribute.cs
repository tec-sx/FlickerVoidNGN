using System.Text;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Templates;

/// <summary>An attribute whose values are known by whose model they come from, before it is said of an element.</summary>
internal sealed class ReadAttribute
{
    public readonly MarkupAttribute Place;
    public readonly TemplatePart[] Parts;

    /// <summary>The style whose variables it may name, or null for the theme's.</summary>
    public readonly StyleBook? Book;

    /// <summary>Whether what uses the view gives any of it, so its words may be any or none.</summary>
    public readonly bool IsGiven;

    public ReadAttribute(MarkupAttribute place, TemplatePart[] parts, StyleBook? book, bool isGiven)
    {
        IsGiven = isGiven;
        Place = place;
        Parts = parts;
        Book = book;
        StringBuilder words = new StringBuilder();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Words == null)
            {
                IsBound = true;
            }

            words.Append(parts[i].Words);
        }

        Words = words.ToString();
    }

    public string Name
    {
        get
        {
            return Place.Name;
        }
    }

    /// <summary>Whether a view model gives any of it.</summary>
    public bool IsBound { get; }

    /// <summary>Its words, when it is nothing else.</summary>
    public string Words { get; }

    /// <summary>Whether its words say yes: words that were given do unless they are none, false or 0; its own file writes true or false.</summary>
    public bool IsTrue
    {
        get
        {
            if (IsGiven)
            {
                return Words.Length > 0 && Words != "false" && Words != "0";
            }

            if (Words != "true" && Words != "false")
            {
                throw new MarkupException(Place, "'" + Words + "' says neither true nor false.");
            }

            return Words == "true";
        }
    }
}
