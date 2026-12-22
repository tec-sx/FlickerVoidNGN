using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory;

/// <summary>Reads the kit's conditions and effects by their names.</summary>
internal sealed class InventoryRuleReader
{
    private readonly Inventories _inventories;
    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public InventoryRuleReader(Inventories inventories, DefinitionLibrary definitions, TagRegistry tags)
    {
        _inventories = inventories;
        _definitions = definitions;
        _tags = tags;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition("carries", ReadCarries);
        rules.RegisterCondition("carriesTagged", ReadCarriesTagged);
        rules.RegisterCondition("hasMoney", ReadHasMoney);
        rules.RegisterCondition("wearing", ReadWearing);
        rules.RegisterEffect("giveItem", ReadGiveItem);
        rules.RegisterEffect("takeItem", ReadTakeItem);
        rules.RegisterEffect("giveMoney", ReadGiveMoney);
        rules.RegisterEffect("takeMoney", ReadTakeMoney);
        rules.RegisterEffect("takeAll", ReadTakeAll);
        rules.RegisterEffect("pickUp", ReadPickUp);
    }

    private InventoryCondition ReadCarries(FieldReader fields)
    {
        return ReadCondition(fields, InventoryRuleType.Carries);
    }

    private InventoryCondition ReadCarriesTagged(FieldReader fields)
    {
        return ReadCondition(fields, InventoryRuleType.CarriesTagged);
    }

    private InventoryCondition ReadHasMoney(FieldReader fields)
    {
        return ReadCondition(fields, InventoryRuleType.HasMoney);
    }

    private InventoryCondition ReadWearing(FieldReader fields)
    {
        return ReadCondition(fields, InventoryRuleType.Wearing);
    }

    private InventoryEffect ReadGiveItem(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.GiveItem);
    }

    private InventoryEffect ReadTakeItem(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.TakeItem);
    }

    private InventoryEffect ReadGiveMoney(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.GiveMoney);
    }

    private InventoryEffect ReadTakeMoney(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.TakeMoney);
    }

    private InventoryEffect ReadTakeAll(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.TakeAll);
    }

    private InventoryEffect ReadPickUp(FieldReader fields)
    {
        return ReadEffect(fields, InventoryRuleType.PickUp);
    }

    private InventoryCondition ReadCondition(FieldReader fields, InventoryRuleType type)
    {
        InventoryCondition condition = new InventoryCondition(_inventories, _tags);
        condition.Type = type;
        condition.On = fields.Subject(RuleSubjectType.Instigator);
        condition.Item = ReadItem(fields, type == InventoryRuleType.Carries || type == InventoryRuleType.Wearing);
        condition.Category = fields.Tag("category"u8, _tags);
        condition.Count = ReadCount(fields, type);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private InventoryEffect ReadEffect(FieldReader fields, InventoryRuleType type)
    {
        InventoryEffect effect = new InventoryEffect(_inventories);
        effect.Type = type;
        effect.On = fields.Subject(RuleSubjectType.Instigator);
        effect.Item = ReadItem(fields, type == InventoryRuleType.GiveItem || type == InventoryRuleType.TakeItem);
        effect.Count = ReadCount(fields, type);
        return effect;
    }

    private static int ReadCount(FieldReader fields, InventoryRuleType type)
    {
        bool money = type == InventoryRuleType.HasMoney || type == InventoryRuleType.GiveMoney || type == InventoryRuleType.TakeMoney;
        if (money)
        {
            return fields.Int("amount"u8, 1, 0, Inventory.MostMoney);
        }

        return fields.Int("count"u8, 1, 0, Inventory.MostCount);
    }

    private ItemReference? ReadItem(FieldReader fields, bool needed)
    {
        Tag id = fields.Tag("item"u8, _tags);
        if (id.IsNone)
        {
            if (needed)
            {
                fields.Tell("item"u8, "is left out.");
            }

            return null;
        }

        return new ItemReference(id, _definitions);
    }
}
