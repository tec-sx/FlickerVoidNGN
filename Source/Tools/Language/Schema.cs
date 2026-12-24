using System.Text.Json;

namespace Straylight.Tools.Language;

/// <summary>One schema in a file: what a value may be.</summary>
internal readonly struct Schema
{
    public Schema(SchemaFile file, JsonElement rule)
    {
        File = file;
        Rule = rule;
    }

    public readonly SchemaFile File;
    public readonly JsonElement Rule;

    /// <summary>What the rule says under the name; false when it says nothing, as one that lets everything be does.</summary>
    public bool TryGet(string name, out JsonElement value)
    {
        value = default;
        return Rule.ValueKind == JsonValueKind.Object && Rule.TryGetProperty(name, out value);
    }

    public Schema Over(JsonElement rule)
    {
        return new Schema(File, rule);
    }
}
