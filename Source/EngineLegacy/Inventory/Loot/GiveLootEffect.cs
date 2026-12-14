using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Inventory.Inventories;
using FlickerVoid.EngineLegacy.Inventory.Rules;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Inventory.Loot;

/// <summary>Rolls a loot table into the subject's inventory, the instigator's by default; entries see the instigator and the subject as target.</summary>
public sealed class GiveLootEffect : Effect
{
    /// <summary>The <see cref="LootTableDefinition"/> data asset.</summary>
    [ContentFile(".fvdata", DataType = "lootTable")]
    public string Table { get; set; } = string.Empty;

    public ContextEntity Subject { get; set; }

    public override string Describe() => $"Give loot from {InventoryContext.Name(Table)}";

    public override void Apply(ConditionContext context)
    {
        LootSystem? loot = context.GetService<LootSystem>();
        if (loot is null || !InventoryContext.TryGetOwner(context, Subject, out InventorySystem _, out Entity receiver))
        {
            return;
        }

        Entity instigator = Entity.Null;
        if (context.Instigator is WorldEntityView view)
        {
            instigator = view.Entity;
        }

        loot.GiveLoot(Table, receiver, instigator);
    }
}
