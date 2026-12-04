using System.Text.Json.Nodes;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>Finds or makes the objects of a character file's own JSON that an edit writes into.</summary>
internal static class CharacterJson
{
    /// <summary>The object at the name under <paramref name="json"/>, made when it has none.</summary>
    public static JsonObject Child(JsonObject json, string name)
    {
        if (json[name] is JsonObject child)
        {
            return child;
        }

        JsonObject added = [];
        json[name] = added;
        return added;
    }
}
