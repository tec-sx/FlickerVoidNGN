using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The scene kind <c>"interactor": { "definition": "Interactor.Player", "focus": "pointer", "player": true }</c> (<c>focus</c>:
/// <c>pointer</c>, <c>nearest</c> or <c>script</c>; <c>nearest</c> when not written). Playing, its entity carries the definition's
/// granted tags.
/// </summary>
public sealed class InteractorKind : ComponentKind
{
    public const string Key = "interactor";

    public readonly ComponentTable<Interactor> Table = new ComponentTable<Interactor>(4);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;
    private readonly TagTable _carried;

    public InteractorKind(DefinitionLibrary definitions, TagRegistry tags, TagTable carried)
        : base(Key, 71)
    {
        SetDefaults("{ \"definition\": \"\", \"focus\": \"nearest\", \"player\": false }");
        SetChoices("focus", new string[] { "nearest", "pointer", "script" });
        _definitions = definitions;
        _tags = tags;
        _carried = carried;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its interactor is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            InteractorDefinition? definition = fields.Definition<InteractorDefinition>("definition"u8, _definitions, context.Tags);
            if (definition is null)
            {
                continue;
            }

            string? focus = fields.Text("focus"u8);
            FocusModeType mode = FocusModeType.Nearest;
            if (focus == "pointer")
            {
                mode = FocusModeType.Pointer;
            }
            else if (focus == "script")
            {
                mode = FocusModeType.Script;
            }
            else if (focus is not null && focus != "nearest")
            {
                context.Problem(i, "its interactor's focus \"" + focus + "\" is none of pointer, nearest and script.");
            }

            bool player = fields.Switch("player"u8, false);
            Add(entities[i], definition, mode, player);
        }
    }

    /// <summary>Makes the entity an interactor of the definition, looking at nothing.</summary>
    public void Add(Entity entity, InteractorDefinition definition, FocusModeType mode, bool isPlayer)
    {
        Table.Remove(entity);
        ref Interactor row = ref Table.Add(entity);
        row.Definition = definition;
        row.Mode = mode;
        row.IsPlayer = isPlayer;
        row.Offer = -1;
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at;
            if (!Table.TryGetRow(entities[i], out at))
            {
                continue;
            }

            ref Interactor row = ref Table.Rows[at];
            if (row.Granted)
            {
                continue;
            }

            Tag[] granted = row.Definition.GrantedTags;
            for (int tag = 0; tag < granted.Length; tag++)
            {
                _carried.Grant(entities[i], granted[tag]);
            }

            row.Granted = true;
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at;
            if (!Table.TryGetRow(entities[i], out at))
            {
                continue;
            }

            ref Interactor row = ref Table.Rows[at];
            if (!row.Granted)
            {
                continue;
            }

            Tag[] granted = row.Definition.GrantedTags;
            for (int tag = 0; tag < granted.Length; tag++)
            {
                _carried.Revoke(entities[i], granted[tag]);
            }

            row.Granted = false;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Interactor row = Table.Rows[at];
            writer.WriteString("definition", _tags.GetName(row.Definition.Id));
            if (row.Mode == FocusModeType.Pointer)
            {
                writer.WriteString("focus", "pointer");
            }
            else if (row.Mode == FocusModeType.Script)
            {
                writer.WriteString("focus", "script");
            }

            if (row.IsPlayer)
            {
                writer.WriteBoolean("player", true);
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
}
