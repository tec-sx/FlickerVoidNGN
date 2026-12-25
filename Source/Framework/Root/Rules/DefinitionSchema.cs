using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>
/// The JSON schema of one kind of definition, by which an IDE checks and completes its files: its fields and no others, every tag
/// where a tag goes, every id of a kind where a reference to it goes, and what <see cref="EditRangeAttribute"/> and
/// <see cref="EditFileAttribute"/> allow.
/// </summary>
internal sealed class DefinitionSchema
{
    private const string TagList = "tag";
    private const string ListsField = "definitions";

    private readonly DefinitionLibrary _library;
    private readonly TagRegistry _tags;
    private readonly JsonObject _lists = new JsonObject();

    private DefinitionSchema(DefinitionLibrary library, TagRegistry tags)
    {
        _library = library;
        _tags = tags;
    }

    public static JsonObject Create(DefinitionLibrary library, TagRegistry tags, string type, JsonTypeInfo json)
    {
        DefinitionSchema schema = new DefinitionSchema(library, tags);

        // The exporter's options take their transform only as they are made.
        JsonSchemaExporterOptions options = new JsonSchemaExporterOptions { TransformSchemaNode = schema.Describe };
        JsonObject root = (JsonObject)json.GetJsonSchemaAsNode(options);
        JsonObject typeField = new JsonObject();
        typeField["const"] = type;
        root["properties"]!["type"] = typeField;
        root[ListsField] = schema._lists;
        return root;
    }

    private JsonNode Describe(JsonSchemaExporterContext context, JsonNode exported)
    {
        JsonObject? described = Find(context.TypeInfo.Type);
        if (described is null)
        {
            described = exported as JsonObject;
            Type? element = context.TypeInfo.ElementType;
            if (described is not null && element is not null && !described.ContainsKey("items"))
            {
                // The exporter leaves out the items it knows nothing of, those with a converter of their own.
                described["items"] = Find(element);
            }
        }

        if (described is null)
        {
            return exported;
        }

        // As the game reads a file: a field it doesn't know is told, one that starts with $ is a note to people.
        if (described.ContainsKey("properties"))
        {
            JsonObject notes = new JsonObject();
            notes["^\\$"] = new JsonObject();
            described["patternProperties"] = notes;
            described["additionalProperties"] = false;
        }

        ICustomAttributeProvider? attributes = context.PropertyInfo?.AttributeProvider;
        if (attributes is not null)
        {
            Limit(described, attributes);
        }

        return described;
    }

    /// <summary>The schema of a type the rules read by a converter of their own; null for any other.</summary>
    private JsonObject? Find(Type type)
    {
        if (type == typeof(Tag))
        {
            return List(TagList, _tags.Names);
        }

        string? referenced = _library.FindReferencedKind(type);
        if (referenced is not null)
        {
            return List(referenced, GetIds(referenced));
        }

        if (type == typeof(ConditionSet) || type == typeof(EffectList))
        {
            return Make("array");
        }

        if (type == typeof(Requirement))
        {
            return Make("object");
        }

        if (type != typeof(LocalizedText))
        {
            return null;
        }

        JsonObject fields = new JsonObject();
        fields["key"] = Make("string");
        fields["text"] = Make("string");
        fields["note"] = Make("string");
        JsonObject text = Make("object");
        text["properties"] = fields;
        return text;
    }

    private static void Limit(JsonObject field, ICustomAttributeProvider attributes)
    {
        object[] ranges = attributes.GetCustomAttributes(typeof(EditRangeAttribute), false);
        if (ranges.Length > 0)
        {
            EditRangeAttribute range = (EditRangeAttribute)ranges[0];
            field["minimum"] = range.Minimum;
            field["maximum"] = range.Maximum;
        }

        object[] files = attributes.GetCustomAttributes(typeof(EditFileAttribute), false);
        if (files.Length > 0)
        {
            EditFileAttribute file = (EditFileAttribute)files[0];
            string extensions = Regex.Escape(string.Join(' ', file.Extensions));
            field["pattern"] = "(" + extensions.Replace("\\ ", "|") + ")$";
        }
    }

    /// <summary>A text out of a list that stands once in the schema.</summary>
    private JsonObject List(string name, ReadOnlySpan<string> texts)
    {
        if (!_lists.ContainsKey(name))
        {
            JsonArray items = new JsonArray();
            for (int i = 0; i < texts.Length; i++)
            {
                items.Add((JsonNode)texts[i]);
            }

            JsonObject list = Make("string");
            list["enum"] = items;
            _lists[name] = list;
        }

        JsonObject reference = new JsonObject();
        reference["$ref"] = "#/" + ListsField + "/" + name;
        return reference;
    }

    private string[] GetIds(string kind)
    {
        List<Definition> definitions = new List<Definition>();
        _library.FindAll(kind, definitions);
        string[] ids = new string[definitions.Count];
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = _tags.GetName(definitions[i].Id);
        }

        return ids;
    }

    private static JsonObject Make(string type)
    {
        JsonObject node = new JsonObject();
        node["type"] = type;
        return node;
    }
}
