using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Templates;

/// <summary>An attribute that says the same as long as the view lives.</summary>
public sealed class TemplateAttribute
{
    public readonly ElementAttributeType Attribute;
    public readonly string Words;

    /// <summary>The words in the pieces they were given in, as each may be the key of a text.</summary>
    public readonly TemplatePart[] Parts;
    public readonly MarkupAttribute Place;

    public TemplateAttribute(ElementAttributeType attribute, string words, TemplatePart[] parts, MarkupAttribute place)
    {
        Attribute = attribute;
        Words = words;
        Parts = parts;
        Place = place;
    }
}
