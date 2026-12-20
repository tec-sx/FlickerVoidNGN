using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Engine.Services.Configuration;

/// <summary>The flat JSON of a settings file: one object naming variables and their values, after the schema it names.</summary>
internal static class SettingsJson
{
    public const string SchemaProperty = "$schema";

    public static readonly JsonDocumentOptions ReadOptions = CreateReadOptions();

    private static readonly JsonWriterOptions WriteOptions = CreateWriteOptions();

    /// <summary>The variables' values by name, sorted, after the schema the file names when there is one.</summary>
    public static string Write(List<ConfigVariable> variables, string? schema)
    {
        ConfigVariable[] sorted = variables.ToArray();
        string[] names = new string[sorted.Length];
        for (int index = 0; index < sorted.Length; index++)
        {
            names[index] = sorted[index].Name;
        }

        Array.Sort(names, sorted, StringComparer.OrdinalIgnoreCase);
        MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream, WriteOptions))
        {
            writer.WriteStartObject();
            if (schema is not null)
            {
                writer.WriteString(SchemaProperty, schema);
            }

            foreach (ConfigVariable variable in sorted)
            {
                writer.WritePropertyName(variable.Name);
                WriteValue(writer, variable);
            }

            writer.WriteEndObject();
        }

        ReadOnlySpan<byte> bytes = new ReadOnlySpan<byte>(stream.GetBuffer(), 0, (int)stream.Length);
        string json = Encoding.UTF8.GetString(bytes);
        return json + "\n";
    }

    public static JsonObject CreateSchema(List<ConfigVariable> variables)
    {
        JsonObject properties = new JsonObject();
        JsonObject schemaProperty = new JsonObject();
        schemaProperty["type"] = "string";
        properties[SchemaProperty] = schemaProperty;
        foreach (ConfigVariable variable in variables)
        {
            JsonObject property = new JsonObject();
            property["description"] = variable.Help;
            switch (variable.Kind)
            {
                case ConfigValueKind.Boolean:
                    property["type"] = "boolean";
                    property["default"] = variable.DefaultText == "true";
                    break;
                case ConfigValueKind.Integer:
                    property["type"] = "integer";
                    property["default"] = JsonNode.Parse(variable.DefaultText);
                    WriteRange(property, variable);
                    break;
                case ConfigValueKind.Number:
                    property["type"] = "number";
                    property["default"] = JsonNode.Parse(variable.DefaultText);
                    WriteRange(property, variable);
                    break;
                case ConfigValueKind.Choice:
                    property["type"] = "string";
                    JsonArray choices = new JsonArray();
                    foreach (string choice in variable.Choices)
                    {
                        JsonNode? value = JsonValue.Create(choice);
                        choices.Add(value);
                    }

                    property["enum"] = choices;
                    property["default"] = variable.DefaultText;
                    break;
                default:
                    property["type"] = "string";
                    property["default"] = variable.DefaultText;
                    break;
            }

            properties[variable.Name] = property;
        }

        JsonObject schema = new JsonObject();
        schema["type"] = "object";
        schema["properties"] = properties;
        schema["additionalProperties"] = false;
        return schema;
    }

    /// <summary>A value as text the variable reads, or null when it is not a boolean, a number or a string.</summary>
    public static string? ReadText(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.Number:
                return value.GetRawText();
            case JsonValueKind.String:
                return value.GetString();
            default:
                return null;
        }
    }

    private static void WriteRange(JsonObject property, ConfigVariable variable)
    {
        if (!variable.HasRange)
        {
            return;
        }

        string minimum = variable.FormatBound(variable.Minimum);
        string maximum = variable.FormatBound(variable.Maximum);
        property["minimum"] = JsonNode.Parse(minimum);
        property["maximum"] = JsonNode.Parse(maximum);
    }

    private static void WriteValue(Utf8JsonWriter writer, ConfigVariable variable)
    {
        switch (variable.Kind)
        {
            case ConfigValueKind.Boolean:
                writer.WriteBooleanValue(variable.Boolean);
                break;
            case ConfigValueKind.Integer:
                writer.WriteNumberValue(variable.Integer);
                break;
            case ConfigValueKind.Number:
                writer.WriteNumberValue(variable.Number);
                break;
            default:
                writer.WriteStringValue(variable.Text);
                break;
        }
    }

    private static JsonDocumentOptions CreateReadOptions()
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.AllowTrailingCommas = true;
        options.CommentHandling = JsonCommentHandling.Skip;
        return options;
    }

    private static JsonWriterOptions CreateWriteOptions()
    {
        JsonWriterOptions options = new JsonWriterOptions();
        options.Indented = true;
        return options;
    }
}
