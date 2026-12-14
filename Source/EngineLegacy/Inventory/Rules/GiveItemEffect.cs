using Arch.Core;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Inventory.Inventories;
using FlickerVoid.EngineLegacy.Inventory.Items;
using FlickerVoid.EngineLegacy.Inventory.Outfits;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Inventory.Rules;

/// <summary>Gives items to the subject, the instigator by default, ignoring carry limits so a story reward is never lost, and optionally wears them.</summary>
public sealed class GiveItemEffect : Effect
{
    /// <summary>The <see cref="ItemDefinition"/> data asset.</summary>
    [ContentFile(".fvdata", DataType = "item")]
    public string Item { get; set; } = string.Empty;

    public int Quantity { get; set; } = 1;

    public ContextEntity Subject { get; set; }

    /// <summary>Wear the item once given.</summary>
    public bool Equip { get; set; }

    public override string Describe() => $"Give {InventoryContext.Name(Item)} x{Quantity}";

    public override void Apply(ConditionContext context)
    {
        ItemDefinition? item = InventoryContext.LoadItem(context, Item);
        if (item is null || !InventoryContext.TryGetOwner(context, Subject, out InventorySystem inventories, out Entity owner))
        {
            return;
        }

        int added = inventories.AddStoryItem(owner, item, Quantity);
        EquipmentSystem? equipment = context.GetService<EquipmentSystem>();
        if (Equip && added > 0 && equipment is not null)
        {
            equipment.Equip(owner, item);
        }
    }
}
