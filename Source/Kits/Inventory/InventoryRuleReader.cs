using System.Text.Json;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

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
        InventoryCondition condition = new InventoryCondition(_inventories, _tags);
        condition.Type = type;
        condition.On = ReadSubject(data);
        condition.Item = ReadItem(data, type == InventoryRuleType.Carries || type == InventoryRuleType.Wearing);
        condition.Category = ReadTag(data, "category"u8);
        condition.Count = ReadCount(data, type);
        JsonElement text;
        if (data.TryGetProperty("failureText"u8, out text))
        {
            condition.FailureText = LocalizedText.Read(text);
        }

        return condition;
    }

    private InventoryEffect ReadEffect(JsonElement data, InventoryRuleType type)
    {
        InventoryEffect effect = new InventoryEffect(_inventories);
        effect.Type = type;
        effect.On = ReadSubject(data);
        effect.Item = ReadItem(data, type == InventoryRuleType.GiveItem || type == InventoryRuleType.TakeItem);
        effect.Count = ReadCount(data, type);
        return effect;
    }

    private static RuleSubjectType ReadSubject(JsonElement data)
    {
        if (KindReading.ReadText(data, "on"u8) == "target")
        {
            return RuleSubjectType.Target;
        }

        return RuleSubjectType.Instigator;
    }

    private static int ReadCount(JsonElement data, InventoryRuleType type)
    {
        bool money = type == InventoryRuleType.HasMoney || type == InventoryRuleType.GiveMoney || type == InventoryRuleType.TakeMoney;
        if (money)
        {
            return (int)KindReading.ReadNumber(data, "amount"u8, 1);
        }

        return (int)KindReading.ReadNumber(data, "count"u8, 1);
    }

    private ItemReference? ReadItem(JsonElement data, bool needed)
    {
        Tag id = ReadTag(data, "item"u8);
        if (id.IsNone)
        {
            if (needed)
            {
                throw new JsonException("An inventory rule names no item.");
            }

            return null;
        }

        return new ItemReference(id, _definitions);
    }

    private Tag ReadTag(JsonElement data, System.ReadOnlySpan<byte> name)
    {
        string? text = KindReading.ReadText(data, name);
        if (text is null)
        {
            return default;
        }

        return _tags.Declare(text);
    }
}
