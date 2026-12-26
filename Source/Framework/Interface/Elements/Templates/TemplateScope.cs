using System.Collections.Generic;

namespace Straylight.Framework.Elements.Templates;

/// <summary>A model the view's elements read: the view's own, an item's of a list, or one that a property of another gives.</summary>
public sealed class TemplateScope
{
    public const int None = -1;

    /// <summary>The scope it is found from; none for the view's own model.</summary>
    public readonly int Parent;

    /// <summary>The Each or Pages whose items these are, or none.</summary>
    public readonly int Items;

    /// <summary>The property of the parent's model that gives this one, or null.</summary>
    public readonly string? Property;

    /// <summary>What reads this model.</summary>
    public readonly List<TemplateBinding> Bindings = new List<TemplateBinding>();

    public TemplateScope(int parent, int items, string? property)
    {
        Parent = parent;
        Items = items;
        Property = property;
    }
}
