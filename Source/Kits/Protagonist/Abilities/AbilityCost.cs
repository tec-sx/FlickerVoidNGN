using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Abilities;

/// <summary>What using an ability changes in an attribute's base: taken when below 0, added above, by <c>perLevel</c> more for each level past the first.</summary>
public sealed class AbilityCost
{
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();
    public float Value;
    public float PerLevel;

    public float GetValue(int level)
    {
        return Value + PerLevel * (level - 1);
    }
}
