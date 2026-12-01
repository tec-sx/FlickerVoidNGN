using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Localization;

namespace FlickerVoid.Engine.Inventory.Items;

/// <summary>Can be used from the inventory, with its owner as instigator and target.</summary>
public sealed class UsableFragment : ItemFragment
{
    /// <summary>What using it is called where the player chooses to, such as Drink; empty for the interface's own word.</summary>
    public LocalizedText Label { get; set; } = new();

    public ConditionSet UseConditions { get; set; } = new();

    public EffectList Effects { get; set; } = new();

    public bool ConsumeOnUse { get; set; } = true;
}
