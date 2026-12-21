using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Map;

/// <summary>
/// The scene kind <c>"mapMarker": { "definition": "Marker.Inn", "label": { "key": ..., "text": "The Lantern" }, "discoveredFact":
/// "Found.Inn", "enabled": true }</c>: a point of interest at its entity. Saves keep whether it is on and found.
/// </summary>
public sealed class MapMarkerKind : ComponentKind
{
    public const string Key = "mapMarker";

    public readonly ComponentTable<MapMarker> Table = new ComponentTable<MapMarker>(16);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public MapMarkerKind(DefinitionLibrary definitions, TagRegistry tags)
        : base(Key, 80)
    {
        SetDefaults("{ \"definition\": \"\", \"label\": { \"key\": \"\", \"text\": \"\" }, \"discoveredFact\": \"\", \"enabled\": true }");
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
                context.Problem(i, "its mapMarker is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(item, this, context, i);

            MarkerDefinition? definition = fields.Definition<MarkerDefinition>("definition"u8, _definitions, context.Tags);
            if (definition is null)
            {
                continue;
            }

            Table.Remove(entities[i]);
            ref MapMarker row = ref Table.Add(entities[i]);
            row.Definition = definition;
            row.Enabled = fields.Switch("enabled"u8, true);
            row.Discovered = !definition.Discover;
            row.Visible = false;
            row.Label = LocalizedText.Empty;
            JsonElement label;
            if (item.TryGetProperty("label"u8, out label))
            {
                row.Label = LocalizedText.Read(label);
            }

            row.DiscoveredFact = default;
            string? fact = fields.Text("discoveredFact"u8);
            if (fact is not null)
            {
                row.DiscoveredFact = _tags.Declare(fact);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            MapMarker row = Table.Rows[at];
            writer.WriteString("definition", _tags.GetName(row.Definition.Id));
            if (!row.Label.IsEmpty)
            {
                writer.WritePropertyName("label");
                row.Label.Write(writer);
            }

            if (!row.DiscoveredFact.IsNone)
            {
                writer.WriteString("discoveredFact", _tags.GetName(row.DiscoveredFact));
            }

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
            if (Table.TryGetRow(entities[i], out at))
            {
                writer.Write(names.GetId(entities[i]));
                writer.Write(Table.Rows[at].Enabled);
                writer.Write(Table.Rows[at].Discovered);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool enabled = reader.ReadBool();
            bool discovered = reader.ReadBool();
            int at;
            if (Table.TryGetRow(names.Find(id), out at))
            {
                Table.Rows[at].Enabled = enabled;
                Table.Rows[at].Discovered = discovered;
                Table.Rows[at].Visible = false;
            }
        }
    }
}
