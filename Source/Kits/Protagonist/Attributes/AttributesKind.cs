using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Attributes;

/// <summary>
/// The scene kind <c>"attributes": { "sheet": "Person.Keeper", "values": [ { "attribute": "Skill.Perception", "value": 5 } ],
/// "modifiers": [ "Modifier.Tired" ] }</c>: whose numbers an entity has. One that names a kept sheet is that person, whose numbers are
/// the game's and not the scene's, so it takes no values of its own; every other has a sheet that lives, and is saved, with it.
/// </summary>
public sealed class AttributesKind : ComponentKind
{
    public const string Key = "attributes";

    public readonly ComponentTable<AttributesRow> Table = new ComponentTable<AttributesRow>(16);

    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;
    private readonly EntityNames _names;
    private readonly LogCategory _log;
    private Sheets? _sheets;

    public AttributesKind(DefinitionLibrary definitions, TagRegistry tags, EntityNames names, LogCategory log)
        : base(Key, 74)
    {
        SetDefaults("{ \"sheet\": \"\", \"values\": [], \"modifiers\": [] }");
        _definitions = definitions;
        _tags = tags;
        _names = names;
        _log = log;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    /// <summary>What makes and works out the sheets, set once as the kit loads.</summary>
    internal Sheets Sheets
    {
        set
        {
            _sheets = value;
        }
    }

    /// <summary>The entity's sheet; null when it has none.</summary>
    public Sheet? Get(Entity entity)
    {
        int at;
        if (!Table.TryGetRow(entity, out at))
        {
            return null;
        }

        return Table.Rows[at].Sheet;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            SheetDefinition? definition = null;
            string named = fields.Text("sheet"u8, string.Empty);
            if (named.Length > 0)
            {
                definition = fields.Definition<SheetDefinition>("sheet"u8, _definitions, _tags);
            }

            JsonElement values;
            bool hasValues = fields.TryGetList("values"u8, out values);
            List<string> modifiers = new List<string>();
            fields.Texts("modifiers"u8, modifiers);
            Remove(entities[i]);
            Sheet? sheet;
            if (definition is not null && definition.Kept)
            {
                sheet = _sheets!.Find(definition.Id);
                if ((hasValues && values.GetArrayLength() > 0) || modifiers.Count > 0)
                {
                    fields.TellWhole("names a kept sheet, whose numbers are the game's, so its values and modifiers are left out.");
                }
            }
            else
            {
                sheet = _sheets!.Make(definition);
                if (hasValues)
                {
                    ReadValues(fields, values, sheet);
                }

                _sheets.Lay(sheet);
                PutModifiers(fields, modifiers, sheet);
            }

            ref AttributesRow row = ref Table.Add(entities[i]);
            row.Sheet = sheet;
            row.Definition = definition;
        }
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at;
            if (!Table.TryGetRow(entities[i], out at) || Table.Rows[at].Sheet is null)
            {
                continue;
            }

            Sheet sheet = Table.Rows[at].Sheet!;
            if (!_sheets!.Bind(sheet, entities[i]))
            {
                string name = _names.GetName(entities[i]);
                string person = _tags.GetName(sheet.Definition!.Id);
                _log.Write(LogLevel.Warning, "'" + name + "' names the kept sheet '" + person + "', which another entity has, so it goes without.");
                Table.Rows[at].Sheet = null;
            }
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Sheet? sheet = Get(entities[i]);
            if (sheet is not null && sheet.Entity == entities[i])
            {
                _sheets!.Unbind(sheet);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        int at;
        if (Table.TryGetRow(entity, out at))
        {
            AttributesRow row = Table.Rows[at];
            if (row.Definition is not null)
            {
                writer.WriteString("sheet", _tags.GetName(row.Definition.Id));
            }

            if (row.Sheet is not null && !row.Sheet.IsKept)
            {
                WriteOwn(row.Sheet, writer);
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
        Sheet? sheet = Get(entity);
        if (sheet is not null && (!sheet.IsKept || sheet.Entity == entity))
        {
            _sheets!.Drop(sheet);
        }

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
            Remove(destroyed[i]);
        }
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Sheet? sheet = Get(entities[i]);
            if (sheet is not null && !sheet.IsKept)
            {
                writer.Write(names.GetId(entities[i]));
                _sheets!.Save(sheet, writer);
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            Sheet? sheet = Get(names.Find(id));
            if (sheet is not null && sheet.IsKept)
            {
                sheet = null;
            }

            _sheets!.Load(sheet, ref reader);
        }
    }

    private void ReadValues(FieldReader fields, JsonElement values, Sheet sheet)
    {
        foreach (JsonElement item in values.EnumerateArray())
        {
            FieldReader value = fields.Over(item, "attributes's value");
            AttributeDefinition? attribute = value.Definition<AttributeDefinition>("attribute"u8, _definitions, _tags);
            float number = value.Number("value"u8, 0, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
            if (attribute is not null)
            {
                sheet.Starts[attribute.Slot] = number;
            }
        }
    }

    private void PutModifiers(FieldReader fields, List<string> names, Sheet sheet)
    {
        for (int i = 0; i < names.Count; i++)
        {
            Tag id;
            ModifierDefinition? modifier = null;
            if (!_tags.TryGet(names[i], out id) || !_definitions.TryGet<ModifierDefinition>(id, out modifier))
            {
                fields.Tell("modifiers"u8, "'" + names[i] + "' is not among the data read.");
                continue;
            }

            _sheets!.PutQuietly(sheet, modifier!);
        }
    }

    // What differs from its definition: the bases, and the modifiers nothing in particular gave, once for each level.
    private void WriteOwn(Sheet sheet, Utf8JsonWriter writer)
    {
        ReadOnlySpan<AttributeDefinition> attributes = _sheets!.Attributes;
        bool any = false;
        for (int i = 0; i < attributes.Length; i++)
        {
            float start = Sheets.GetStart(sheet.Definition, attributes[i]);
            if (sheet.Bases[i] == start)
            {
                continue;
            }

            if (!any)
            {
                writer.WriteStartArray("values");
                any = true;
            }

            writer.WriteStartObject();
            writer.WriteString("attribute", _tags.GetName(attributes[i].Id));
            writer.WriteNumber("value", sheet.Bases[i]);
            writer.WriteEndObject();
        }

        if (any)
        {
            writer.WriteEndArray();
        }

        any = false;
        ReadOnlySpan<AppliedModifier> modifiers = sheet.Modifiers;
        for (int i = 0; i < modifiers.Length; i++)
        {
            if (!modifiers[i].Source.IsNone)
            {
                continue;
            }

            if (!any)
            {
                writer.WriteStartArray("modifiers");
                any = true;
            }

            for (int level = 0; level < modifiers[i].Level; level++)
            {
                writer.WriteStringValue(_tags.GetName(modifiers[i].Definition.Id));
            }
        }

        if (any)
        {
            writer.WriteEndArray();
        }
    }
}
