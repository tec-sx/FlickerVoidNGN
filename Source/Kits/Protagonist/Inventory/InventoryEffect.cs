using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The kit's effects, on the instigator unless <c>"on": "target"</c>: <c>giveItem</c> and <c>takeItem</c> (<c>item</c>, <c>count</c>),
/// <c>giveMoney</c> and <c>takeMoney</c> (<c>amount</c>), <c>takeAll</c> (everything of the target to the instigator: a chest looted)
/// and <c>pickUp</c> (the items lying at the target to the instigator).
/// </summary>
public sealed class InventoryEffect : Effect
{
    public InventoryRuleType Type;
    public RuleSubjectType On;
    public DefinitionRef<ItemDefinition> Item = new DefinitionRef<ItemDefinition>();
    public int Count = 1;

    private readonly Inventories _inventories;

    public InventoryEffect(Inventories inventories)
    {
        _inventories = inventories;
    }

    public override void Apply(in RuleContext context)
    {
        Entity owner = context.Get(On);
        switch (Type)
        {
            case InventoryRuleType.GiveMoney:
                _inventories.ChangeMoney(owner, Count);
                return;
            case InventoryRuleType.TakeMoney:
                _inventories.ChangeMoney(owner, -Count);
                return;
            case InventoryRuleType.TakeAll:
                _inventories.MoveAll(context.Target, context.Instigator);
                return;
            case InventoryRuleType.PickUp:
                _inventories.PickUp(context.Instigator, context.Target);
                return;
        }

        ItemDefinition? item = Item.Value;
        if (item is null)
        {
            return;
        }

        if (Type == InventoryRuleType.GiveItem)
        {
            _inventories.Give(owner, item, Count);
        }
        else
        {
            _inventories.Take(owner, item, Count);
        }
    }
}
