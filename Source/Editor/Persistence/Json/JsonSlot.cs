using System.Text.Json;

namespace Straylight.Editor.Persistence.Json;

/// <summary>A member or a row as it is now, and which of the file's items it was; -1 for a new one.</summary>
internal readonly struct JsonSlot
{
    public readonly int Old;
    public readonly string? Name;
    public readonly JsonElement Value;

    public JsonSlot(int old, string? name, JsonElement value)
    {
        Old = old;
        Name = name;
        Value = value;
    }
}
