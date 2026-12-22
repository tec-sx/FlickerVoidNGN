using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Interaction.Interactors;

/// <summary>
/// The scene kind <c>"interactor": { "definition": "Interactor.Player", "focus": "pointer" }</c> (<c>focus</c>:
/// <c>pointer</c>, <c>nearest</c> or <c>script</c>, the one when not written, which looks for nothing by itself). Playing, its entity carries the definition's
/// granted tags.
/// </summary>
public sealed class InteractorKind : ComponentKind
{
    public const string Key = "interactor";

    public readonly ComponentTable<Interactor> Table = new ComponentTable<Interactor>(4);

    private static readonly string[] FocusNames = new string[] { "pointer", "nearest", "script" };

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;
    private readonly TagTable _carried;

    public InteractorKind(DefinitionLibrary definitions, TagRegistry tags, TagTable carried)
        : base(Key, 71)
    {
        BelongsToWorld = true;
        SetDefaults("{ \"definition\": \"\", \"focus\": \"script\" }");
        SetChoices("focus", FocusNames);
        _definitions = definitions;
        _tags = tags;
        _carried = carried;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            InteractorDefinition? definition = fields.Definition<InteractorDefinition>("definition"u8, _definitions, context.Tags);
            if (definition is null)
            {
                continue;
            }

            int mode = fields.Word("focus"u8, FocusNames, (int)FocusModeType.Script);
            Add(entities[i], definition, (FocusModeType)mode);
        }
    }

    /// <summary>Makes the entity an interactor of the definition, looking at nothing.</summary>
    public void Add(Entity entity, InteractorDefinition definition, FocusModeType mode)
    {
        Table.Remove(entity);
        ref Interactor row = ref Table.Add(entity);
        row.Definition = definition;
        row.Mode = mode;
        row.Offer = -1;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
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
            if (row.Mode != FocusModeType.Script)
            {
                writer.WriteString("focus", FocusNames[(int)row.Mode]);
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

    /// <summary>What an interactor did in reach, so a load does not have it done by itself again.</summary>
    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at;
            if (!Table.TryGetRow(entities[i], out at) || Table.Rows[at].Done.IsNone)
            {
                continue;
            }

            writer.Write(names.GetId(entities[i]));
            writer.Write(names.GetId(Table.Rows[at].Done));
            writer.Write(Table.Rows[at].DoneOffers);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            EntityId done = reader.ReadId();
            int offers = reader.ReadInt();
            Entity entity = names.Find(id);
            int at;
            if (Table.TryGetRow(entity, out at))
            {
                Table.Rows[at].Done = names.Find(done);
                Table.Rows[at].DoneOffers = offers;
            }
        }
    }
}
