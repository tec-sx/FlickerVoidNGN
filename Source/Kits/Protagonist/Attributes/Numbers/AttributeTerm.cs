using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>One part of an attribute worked out from others: <c>{ "attribute": "Skill.Strength", "times": 25 }</c>.</summary>
public sealed class AttributeTerm
{
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();

    [EditRange(-1000, 1000)]
    public float Times = 1;
}
