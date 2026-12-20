using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Inventory;

/// <summary>
/// The scene kind <c>"pickup": { "item": "Item.Ale", "count": 1 }</c>: items lying in the world, taken by the effect <c>pickUp</c>;
/// one taken whole is destroyed, which the scene's save keeps; saves keep how many are left of one taken in part.
/// </summary>
public sealed class PickupKind : ComponentKind
{
    public const string Key = "pickup";

    public readonly ComponentTable<Pickup> Table = new ComponentTable<Pickup>(8);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public PickupKind(DefinitionLibrary definitions, TagRegistry tags)
        : base(Key, 76)
    {
        SetDefaults("{ \"item\": \"\", \"count\": 1 }");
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

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            string? name = KindReading.ReadText(item, "item"u8);
            Tag id;
            ItemDefinition? definition = null;
            if (name is null || !_tags.TryGet(name, out id) || !_definitions.TryGet<ItemDefinition>(id, out definition))
            {
                context.Problem(i, "its pickup names the item '" + name + "', which is not among the data read.");
                continue;
            }

            Table.Remove(entities[i]);
            ref Pickup row = ref Table.Add(entities[i]);
            row.Item = definition!;
            row.Count = (int)KindReading.ReadNumber(item, "count"u8, 1);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Pickup row = Table.Rows[at];
            writer.WriteString("item", _tags.GetName(row.Item.Id));
            if (row.Count != 1)
            {
                writer.WriteNumber("count", row.Count);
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
            int at;
            if (Table.TryGetRow(entities[i], out at))
            {
                writer.Write(names.GetId(entities[i]));
                writer.Write(Table.Rows[at].Count);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            int count = reader.ReadInt();
            int at;
            if (Table.TryGetRow(names.Find(id), out at))
            {
                Table.Rows[at].Count = count;
            }
        }
    }
}
