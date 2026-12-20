using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The scene kind <c>"inventory": { "capacity": 20, "maxWeight": 0, "money": 5, "items": [ { "item": "Item.Ale", "count": 2 } ],
/// "worn": [ "Item.Coat" ] }</c> on the protagonist, a chest or a shopkeeper. Saves keep what it holds, its money and what it wears.
/// </summary>
public sealed class InventoryKind : ComponentKind
{
    public const string Key = "inventory";

    public readonly ComponentTable<InventoryRow> Table = new ComponentTable<InventoryRow>(8);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public InventoryKind(DefinitionLibrary definitions, TagRegistry tags)
        : base(Key, 75)
    {
        SetDefaults("{ \"capacity\": 0, \"maxWeight\": 0, \"money\": 0, \"items\": [], \"worn\": [] }");
        _definitions = definitions;
        _tags = tags;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    /// <summary>The entity's inventory; null when it has none.</summary>
    public Inventory? Get(Entity entity)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return null;
        }

        return Table.Rows[at].Items;
    }

    /// <summary>Gives the entity an empty inventory, or gives back the one it has.</summary>
    public Inventory Add(Entity entity)
    {
        Inventory? found = Get(entity);
        if (found is not null)
        {
            return found;
        }

        ref InventoryRow row = ref Table.Add(entity);
        row.Items = new Inventory();
        return row.Items;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its inventory is not an object.");
                continue;
            }

            Table.Remove(entities[i]);
            Inventory inventory = Add(entities[i]);
            inventory.Capacity = (int)KindReading.ReadNumber(item, "capacity"u8, 0);
            inventory.MaxWeight = KindReading.ReadNumber(item, "maxWeight"u8, 0);
            inventory.Money = (int)KindReading.ReadNumber(item, "money"u8, 0);
            JsonElement items;
            if (item.TryGetProperty("items"u8, out items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement stack in items.EnumerateArray())
                {
                    ItemDefinition? definition = Find(KindReading.ReadText(stack, "item"u8), context, i);
                    int count = (int)KindReading.ReadNumber(stack, "count"u8, 1);
                    if (definition is not null)
                    {
                        inventory.Add(definition, count);
                    }
                }
            }

            JsonElement worn;
            if (item.TryGetProperty("worn"u8, out worn) && worn.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement name in worn.EnumerateArray())
                {
                    ItemDefinition? definition = Find(name.GetString(), context, i);
                    if (definition is not null && inventory.Count(definition) > 0)
                    {
                        inventory.Equip(definition);
                    }
                }
            }
        }
    }

    private ItemDefinition? Find(string? name, SceneContext context, int row)
    {
        Tag id;
        ItemDefinition? definition = null;
        if (name is null || !_tags.TryGet(name, out id) || !_definitions.TryGet<ItemDefinition>(id, out definition))
        {
            context.Problem(row, "its inventory names the item '" + name + "', which is not among the data read.");
            return null;
        }

        return definition;
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        Inventory? inventory = Get(entity);
        if (inventory is not null)
        {
            if (inventory.Capacity > 0)
            {
                writer.WriteNumber("capacity", inventory.Capacity);
            }

            if (inventory.MaxWeight > 0)
            {
                writer.WriteNumber("maxWeight", inventory.MaxWeight);
            }

            if (inventory.Money != 0)
            {
                writer.WriteNumber("money", inventory.Money);
            }

            writer.WriteStartArray("items");
            ReadOnlySpan<ItemStack> stacks = inventory.Stacks;
            for (int i = 0; i < stacks.Length; i++)
            {
                writer.WriteStartObject();
                writer.WriteString("item", _tags.GetName(stacks[i].Item.Id));
                writer.WriteNumber("count", stacks[i].Count);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            if (inventory.WornCount > 0)
            {
                writer.WriteStartArray("worn");
                for (int i = 0; i < inventory.WornCount; i++)
                {
                    ItemDefinition worn = inventory.GetWorn(i);
                    writer.WriteStringValue(_tags.GetName(worn.Id));
                }

                writer.WriteEndArray();
            }
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return Table.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        Table.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (Table.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Table.Remove(destroyed[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Inventory? inventory = Get(entities[i]);
            if (inventory is null)
            {
                continue;
            }

            writer.Write(names.GetId(entities[i]));
            writer.Write(inventory.Money);
            ReadOnlySpan<ItemStack> stacks = inventory.Stacks;
            writer.Write(stacks.Length);
            for (int s = 0; s < stacks.Length; s++)
            {
                writer.Write(stacks[s].Item.Id);
                writer.Write(stacks[s].Count);
            }

            writer.Write(inventory.WornCount);
            for (int w = 0; w < inventory.WornCount; w++)
            {
                ItemDefinition worn = inventory.GetWorn(w);
                writer.Write(worn.Id);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            Inventory? inventory = Get(names.Find(id));
            int capacity = 0;
            float maxWeight = 0;
            if (inventory is not null)
            {
                capacity = inventory.Capacity;
                maxWeight = inventory.MaxWeight;
                inventory.Clear();
                inventory.Capacity = 0;
                inventory.MaxWeight = 0;
            }

            int money = reader.ReadInt();
            int stacks = reader.ReadInt();
            for (int s = 0; s < stacks; s++)
            {
                Tag item = reader.ReadTag();
                int count = reader.ReadInt();
                ItemDefinition? definition;
                if (inventory is not null && _definitions.TryGet<ItemDefinition>(item, out definition))
                {
                    inventory.Add(definition!, count);
                }
            }

            int worn = reader.ReadInt();
            for (int w = 0; w < worn; w++)
            {
                Tag item = reader.ReadTag();
                ItemDefinition? definition;
                if (inventory is not null && _definitions.TryGet<ItemDefinition>(item, out definition))
                {
                    inventory.Equip(definition!);
                }
            }

            if (inventory is not null)
            {
                inventory.Money = money;
                inventory.Capacity = capacity;
                inventory.MaxWeight = maxWeight;
            }
        }
    }
}
