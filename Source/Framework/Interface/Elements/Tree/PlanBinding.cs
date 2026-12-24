using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What of an element is set from a model, or as the file writes it, and the parts the value is made of.</summary>
internal sealed class PlanBinding
{
    /// <summary>The element, as its block counts them.</summary>
    public int Local;

    public ElementAttributeType Attribute;
    public StylePropertyType Property;
    public ElementStates Class;
    public PlanPart[] Parts = System.Array.Empty<PlanPart>();
    public MarkupAttribute Place = null!;
}
