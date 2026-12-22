using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The scene kind <c>"interactable": { "definition": "Interactable.Bell", "enabled": true }</c>. Saves keep whether it is on, its
/// cooldown and the uses left of its offers.
/// </summary>
public sealed class InteractableKind : ComponentKind
{
    public const string Key = "interactable";

    public readonly ComponentTable<Interactable> Table = new ComponentTable<Interactable>(8);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public InteractableKind(DefinitionLibrary definitions, TagRegistry tags)
        : base(Key, 70)
    {
        SetDefaults("{ \"definition\": \"\", \"enabled\": true }");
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
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its interactable is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            InteractableDefinition? definition = fields.Definition<InteractableDefinition>("definition"u8, _definitions, context.Tags);
            if (definition is null)
            {
                continue;
            }

            if (definition.Offers.Length > InteractableDefinition.MaxOffers)
            {
                context.Problem(i, "its interactable has more than four offers; the rest are left out.");
            }

            bool enabled = fields.Switch("enabled"u8, true);
            Add(entities[i], definition, enabled);
        }
    }

    /// <summary>Makes the entity an interactable of the definition, its offers' uses full.</summary>
    public void Add(Entity entity, InteractableDefinition definition, bool enabled)
    {
        Table.Remove(entity);
        ref Interactable row = ref Table.Add(entity);
        row.Definition = definition;
        row.Enabled = enabled;
        row.Busy = false;
        row.CooldownLeft = 0;
        int count = Math.Min(definition.Offers.Length, InteractableDefinition.MaxOffers);
        for (int i = 0; i < InteractableDefinition.MaxOffers; i++)
        {
            int uses = 0;
            if (i < count)
            {
                uses = definition.Offers[i].Uses;
            }

            row.Uses[i] = uses;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            Interactable row = Table.Rows[at];
            writer.WriteString("definition", _tags.GetName(row.Definition.Id));
            if (!row.Enabled)
            {
                writer.WriteBoolean("enabled", false);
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
            if (!Table.TryGetRow(entities[i], out at))
            {
                continue;
            }

            Interactable row = Table.Rows[at];
            writer.Write(names.GetId(entities[i]));
            writer.Write(row.Enabled);
            writer.Write(row.CooldownLeft);
            for (int offer = 0; offer < InteractableDefinition.MaxOffers; offer++)
            {
                writer.Write(row.Uses[offer]);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool enabled = reader.ReadBool();
            float cooldown = reader.ReadNumber();
            OfferUses uses = new OfferUses();
            for (int offer = 0; offer < InteractableDefinition.MaxOffers; offer++)
            {
                uses[offer] = reader.ReadInt();
            }

            Entity entity = names.Find(id);
            int at;
            if (!Table.TryGetRow(entity, out at))
            {
                continue;
            }

            ref Interactable row = ref Table.Rows[at];
            row.Enabled = enabled;
            row.CooldownLeft = cooldown;
            row.Uses = uses;
            row.Busy = false;
        }
    }
}
