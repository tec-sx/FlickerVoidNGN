using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The kit's conditions, about the instigator unless <c>"on": "target"</c>: <c>carries</c> (<c>item</c>, at least <c>count</c>, 1 when
/// not written), <c>carriesTagged</c> (<c>category</c>, <c>count</c>), <c>hasMoney</c> (<c>amount</c>) and <c>wearing</c> (<c>item</c>).
/// </summary>
public sealed class InventoryCondition : Condition
{
    public InventoryRuleType Type;
    public RuleSubjectType On;
    public DefinitionRef<ItemDefinition> Item = new DefinitionRef<ItemDefinition>();
    public Tag Category;
    public int Count = 1;

    private readonly Inventories _inventories;
    private readonly TagRegistry _tags;

    public InventoryCondition(Inventories inventories, TagRegistry tags)
    {
        _inventories = inventories;
        _tags = tags;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity owner = context.Get(On);
        Inventory? inventory = _inventories.Get(owner);
        if (inventory is null)
        {
            return false;
        }

        switch (Type)
        {
            case InventoryRuleType.CarriesTagged:
                return inventory.CountTagged(Category, _tags) >= Count;
            case InventoryRuleType.HasMoney:
                return inventory.Money >= Count;
            case InventoryRuleType.Wearing:
            {
                ItemDefinition? worn = Item.Value;
                return worn is not null && inventory.IsWearing(worn);
            }

            default:
            {
                ItemDefinition? item = Item.Value;
                return item is not null && inventory.Count(item) >= Count;
            }
        }
    }
}
