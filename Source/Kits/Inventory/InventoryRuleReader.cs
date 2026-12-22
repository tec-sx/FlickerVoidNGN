using System.Text.Json;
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

    private InventoryCondition ReadCarries(JsonElement data)
    {
        return ReadCondition(data, InventoryRuleType.Carries);
    }

    private InventoryCondition ReadCarriesTagged(JsonElement data)
    {
        return ReadCondition(data, InventoryRuleType.CarriesTagged);
    }

    private InventoryCondition ReadHasMoney(JsonElement data)
    {
        return ReadCondition(data, InventoryRuleType.HasMoney);
    }

    private InventoryCondition ReadWearing(JsonElement data)
    {
        return ReadCondition(data, InventoryRuleType.Wearing);
    }

    private InventoryEffect ReadGiveItem(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.GiveItem);
    }

    private InventoryEffect ReadTakeItem(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.TakeItem);
    }

    private InventoryEffect ReadGiveMoney(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.GiveMoney);
    }

    private InventoryEffect ReadTakeMoney(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.TakeMoney);
    }

    private InventoryEffect ReadTakeAll(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.TakeAll);
    }

    private InventoryEffect ReadPickUp(JsonElement data)
    {
        return ReadEffect(data, InventoryRuleType.PickUp);
    }

    private InventoryCondition ReadCondition(JsonElement data, InventoryRuleType type)
    {
        FieldReader fields = FieldReader.ForRule(data);
        InventoryCondition condition = new InventoryCondition(_inventories, _tags);
        condition.Type = type;
        condition.On = fields.Subject(RuleSubjectType.Instigator);
        condition.Item = ReadItem(fields, type == InventoryRuleType.Carries || type == InventoryRuleType.Wearing);
        condition.Category = fields.Tag("category"u8, _tags);
        condition.Count = ReadCount(fields, type);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private InventoryEffect ReadEffect(JsonElement data, InventoryRuleType type)
    {
        FieldReader fields = FieldReader.ForRule(data);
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
