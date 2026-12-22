using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction;

/// <summary>The scene kind <c>"lock": { "locked": true, "needs": { "key": ..., "text": "Locked" } }</c>; saves keep whether it is locked.</summary>
public sealed class LockKind : ComponentKind
{
    public const string Key = "lock";

    public readonly ComponentTable<Lock> Table = new ComponentTable<Lock>(4);

    private readonly RuleChanges _changes;

    public LockKind(RuleChanges changes)
        : base(Key, 72)
    {
        _changes = changes;
        SetDefaults("{ \"locked\": true, \"needs\": { \"key\": \"\", \"text\": \"\" } }");
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public bool IsLocked(Entity entity)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return false;
        }

        return Table.Rows[at].Locked;
    }

    /// <summary>Locks or unlocks a thing with a lock; false when it has none.</summary>
    public bool SetLocked(Entity entity, bool locked)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return false;
        }

        Table.Rows[at].Locked = locked;
        _changes.Move();
        return true;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its lock is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            Table.Remove(entities[i]);
            ref Lock row = ref Table.Add(entities[i]);
            row.Locked = fields.Switch("locked"u8, true);
            JsonElement needs;
            row.Needs = LocalizedText.Empty;
            if (item.TryGetProperty("needs"u8, out needs))
            {
                row.Needs = LocalizedText.Read(needs);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Lock row = Table.Rows[at];
            writer.WriteBoolean("locked", row.Locked);
            if (!row.Needs.IsEmpty)
            {
                writer.WritePropertyName("needs");
                row.Needs.Write(writer);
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
                writer.Write(Table.Rows[at].Locked);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool locked = reader.ReadBool();
            SetLocked(names.Find(id), locked);
        }
    }
}
