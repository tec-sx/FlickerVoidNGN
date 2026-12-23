using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Scenes;

/// <summary>
/// The entity tags' kind: <c>"tags": ["Interactable.Door", "Status.Locked"]</c>, each tag one given to the entity. A tag nobody
/// declared is a problem and is skipped. Saves keep each entity's tags by name, with how
/// many times each was given; those only held (<see cref="TagTable.Hold"/>) are their giver's to give again.
/// </summary>
public sealed class TagKind : ComponentKind
{
    public const string Key = "tags";

    private readonly TagTable _table;
    private readonly TagRegistry _tags;

    public TagKind(TagTable table, TagRegistry tags)
        : base(Key, 1)
    {
        _table = table;
        _tags = tags;
        ReadsAnyValue = true;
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
        Span<char> chars = stackalloc char[SceneText.MaxWordLength];
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement list = data[i];
            if (list.ValueKind != JsonValueKind.Array)
            {
                context.Problem(i, "its tags are not a list of names.");
                continue;
            }

            foreach (JsonElement item in list.EnumerateArray())
            {
                Tag tag;
                if (!TryFind(item, chars, out tag))
                {
                    context.Problem(i, "the tag '" + item.ToString() + "' was not declared.");
                    continue;
                }

                _table.Grant(entities[i], tag);
            }
        }
    }

    private bool TryFind(JsonElement item, Span<char> chars, out Tag tag)
    {
        int length = SceneText.CopyPlainString(item, chars);
        if (length >= 0)
        {
            return _tags.TryGet(chars.Slice(0, length), out tag);
        }

        string? name = null;
        if (item.ValueKind == JsonValueKind.String)
        {
            name = item.GetString();
        }

        if (name is null)
        {
            tag = Tag.None;
            return false;
        }

        return _tags.TryGet(name, out tag);
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ReadOnlySpan<Tag> given = _table.Get(entity);
        writer.WriteStartArray();
        for (int i = 0; i < given.Length; i++)
        {
            int count = _table.CountKept(entity, given[i]);
            string name = _tags.GetName(given[i]);
            for (int n = 0; n < count; n++)
            {
                writer.WriteStringValue(name);
            }
        }

        writer.WriteEndArray();
    }

    public override bool Has(Entity entity)
    {
        return _table.Get(entity).Length > 0;
    }

    public override void Remove(Entity entity)
    {
        _table.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _table.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            ReadOnlySpan<Tag> given = _table.Get(entity);
            if (given.Length == 0)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(given.Length);
            for (int t = 0; t < given.Length; t++)
            {
                writer.Write(given[t]);
                writer.Write(_table.CountKept(entity, given[t]));
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            _table.Remove(entities[i]);
        }

        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            int count = reader.ReadInt();
            Entity entity = names.Find(id);
            for (int t = 0; t < count; t++)
            {
                Tag tag = reader.ReadTag();
                int grants = reader.ReadInt();
                if (entity.IsNone || tag.IsNone)
                {
                    continue;
                }

                for (int n = 0; n < grants; n++)
                {
                    _table.Grant(entity, tag);
                }
            }
        }
    }
}
