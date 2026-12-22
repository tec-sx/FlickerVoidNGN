using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The scene kind <c>"toggle": { "on": false, "onEffects": [ ... ], "offEffects": [ ... ] }</c>: a lever, a lamp, a tap. Saves keep
/// whether it is on; turning it applies the effects of the side it turns to.
/// </summary>
public sealed class ToggleKind : ComponentKind
{
    public const string Key = "toggle";

    public readonly ComponentTable<Toggle> Table = new ComponentTable<Toggle>(4);

    private readonly RuleTypes _rules;
    private readonly RuleChanges _changes;

    public ToggleKind(RuleTypes rules, RuleChanges changes)
        : base(Key, 73)
    {
        SetDefaults("{ \"on\": false, \"onEffects\": [], \"offEffects\": [] }");
        _rules = rules;
        _changes = changes;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public bool IsOn(Entity entity)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return false;
        }

        return Table.Rows[at].On;
    }

    /// <summary>Turns the thing to the side given and applies that side's effects; false when it has no toggle, is there already, or is asked by those effects.</summary>
    public bool Set(Entity entity, bool on, in RuleContext context)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return false;
        }

        ref Toggle row = ref Table.Rows[at];
        if (row.On == on || row.IsTurning)
        {
            return false;
        }

        row.On = on;
        _changes.Move();
        EffectList effects = row.OffEffects;
        if (on)
        {
            effects = row.OnEffects;
        }

        // The effects may add or remove toggles, so the row is found again.
        row.IsTurning = true;
        try
        {
            effects.Apply(in context);
        }
        finally
        {
            if (Table.TryGetRow(entity, out at))
            {
                Table.Rows[at].IsTurning = false;
            }
        }

        return true;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            Table.Remove(entities[i]);
            ref Toggle row = ref Table.Add(entities[i]);
            row.On = fields.Switch("on"u8, false);
            row.OnEffects = ReadEffects(item, "onEffects"u8, out row.OnText);
            row.OffEffects = ReadEffects(item, "offEffects"u8, out row.OffText);
        }
    }

    private EffectList ReadEffects(JsonElement item, ReadOnlySpan<byte> name, out string? text)
    {
        JsonElement effects;
        text = null;
        if (item.TryGetProperty(name, out effects))
        {
            text = effects.GetRawText();
            return _rules.ReadEffects(effects);
        }

        return EffectList.Empty;
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Toggle row = Table.Rows[at];
            if (row.On)
            {
                writer.WriteBoolean("on", true);
            }

            if (row.OnText is not null)
            {
                writer.WritePropertyName("onEffects");
                writer.WriteRawValue(row.OnText);
            }

            if (row.OffText is not null)
            {
                writer.WritePropertyName("offEffects");
                writer.WriteRawValue(row.OffText);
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
                writer.Write(Table.Rows[at].On);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool on = reader.ReadBool();
            Entity entity = names.Find(id);
            int at;
            if (Table.TryGetRow(entity, out at))
            {
                Table.Rows[at].On = on;
            }
        }
    }
}
