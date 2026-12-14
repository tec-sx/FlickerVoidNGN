using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Inventory.Inventories;

namespace FlickerVoid.EngineLegacy.Inventory.Rules;

/// <summary>The subject, the instigator by default, has at least the amount of money.</summary>
public sealed class HasMoneyCondition : Condition
{
    public int Amount { get; set; } = 1;

    public ContextEntity Subject { get; set; }

    public override string Describe() => $"Has {Amount} money";

    protected override bool Evaluate(ConditionContext context)
    {
        if (!InventoryContext.TryGetOwner(context, Subject, out InventorySystem inventories, out Entity owner))
        {
            return false;
        }

        return inventories.CanAfford(owner, Amount);
    }
}
