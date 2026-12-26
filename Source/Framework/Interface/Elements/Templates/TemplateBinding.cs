using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>An attribute whose value a view model gives: the element, what of it, and the parts it is made of.</summary>
public sealed class TemplateBinding
{
    /// <summary>The element, as the template counts them.</summary>
    public readonly int Node;

    public readonly ElementAttributeType Attribute;

    /// <summary>The style's property, for an attribute that is one.</summary>
    public readonly StylePropertyType Property;

    /// <summary>The class it puts on and takes off, for a class.</summary>
    public readonly ElementStates Class;

    /// <summary>The value's parts; more than one only for a text.</summary>
    public readonly TemplatePart[] Parts;

    /// <summary>Where the file says it.</summary>
    public readonly MarkupAttribute Place;

    public TemplateBinding(int node, ElementAttributeType attribute, StylePropertyType property, ElementStates worn, TemplatePart[] parts, MarkupAttribute place)
    {
        Node = node;
        Attribute = attribute;
        Property = property;
        Class = worn;
        Parts = parts;
        Place = place;
    }
}
