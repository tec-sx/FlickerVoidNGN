using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Templates;

/// <summary>A piece of an attribute's value once it is known whose model it reads: words, or a property of a scope's model.</summary>
public sealed class TemplatePart
{
    /// <summary>The words as they stand; null for a value read.</summary>
    public readonly string? Words;

    /// <summary>The scope whose model is read.</summary>
    public readonly int Scope;

    /// <summary>The property read, or null for the model or item itself.</summary>
    public readonly string? Property;

    public readonly BindingTestType Test;
    public readonly string? Compared;
    public readonly string? Format;

    public TemplatePart(string words)
    {
        Words = words;
        Scope = TemplateScope.None;
    }

    public TemplatePart(int scope, string? property, BindingTestType test, string? compared, string? format)
    {
        Scope = scope;
        Property = property;
        Test = test;
        Compared = compared;
        Format = format;
    }
}
