using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes.Modifiers;

/// <summary>
/// One change a modifier makes: <c>{ "attribute": "Skill.Stealth", "op": "add", "value": -2, "perLevel": -1, "while": [ ... ] }</c>. It
/// counts while its own conditions hold.
/// </summary>
public sealed class ModifierLine
{
    public DefinitionRef<AttributeDefinition> Attribute = new DefinitionRef<AttributeDefinition>();
    public ModifierOpType Op;

    [EditRange(-AttributeDefinition.MostNumber, AttributeDefinition.MostNumber)]
    public float Value;

    /// <summary>Added to the value for each level above the first.</summary>
    [EditRange(-AttributeDefinition.MostNumber, AttributeDefinition.MostNumber)]
    public float PerLevel;

    public ConditionSet While = ConditionSet.Empty;

    public float GetValue(int level)
    {
        return Value + PerLevel * (level - 1);
    }
}
