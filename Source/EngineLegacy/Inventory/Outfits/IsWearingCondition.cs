using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Entities;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Inventory.Items;
using FlickerVoid.EngineLegacy.Inventory.Rules;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Inventory.Outfits;

/// <summary>The subject, the instigator by default, wears the item, or with no item anything that grants the tag or a tag under it.</summary>
public sealed class IsWearingCondition : Condition
{
    /// <summary>The <see cref="ItemDefinition"/> data asset; empty checks <see cref="GrantedTag"/>.</summary>
    [ContentFile(".fvdata", DataType = "item")]
    public string Item { get; set; } = string.Empty;

    public Tag GrantedTag { get; set; }

    public ContextEntity Subject { get; set; }

    public override string Describe()
    {
        if (Item.Length > 0)
        {
            return $"Wearing {InventoryContext.Name(Item)}";
        }

        return $"Wearing {GrantedTag}";
    }

    protected override bool Evaluate(ConditionContext context)
    {
        IEntityView? subject = context.GetEntity(Subject);
        if (subject is null || !subject.TryGet(out ActiveEquipment equipment))
        {
            return false;
        }

        if (Item.Length == 0)
        {
            List<Tag> granted = EquipmentSystem.GetGrantedTags(equipment);
            return granted.Exists(tag => tag.MatchesTag(GrantedTag));
        }

        ItemDefinition? item = InventoryContext.LoadItem(context, Item);
        return item is not null && equipment.Items.Exists(worn => worn.Item == item);
    }
}
