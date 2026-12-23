using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>What a sheet starts an attribute with: <c>{ "attribute": "Skill.Perception", "value": 4 }</c>.</summary>
public sealed class SheetValue
{
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();

    [EditRange(-AttributeDefinition.MostNumber, AttributeDefinition.MostNumber)]
    public float Value;
}
