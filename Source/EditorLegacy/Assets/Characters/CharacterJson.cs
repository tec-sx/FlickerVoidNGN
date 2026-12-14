using System.Text.Json.Nodes;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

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

    /// <summary>Sets the value at the path of names under <paramref name="json"/>, making the objects on the way.</summary>
    public static void Set(JsonObject json, JsonNode? value, params string[] path)
    {
        JsonObject parent = json;
        for (int step = 0; step < path.Length - 1; step++)
        {
            parent = Child(parent, path[step]);
        }

        parent[path[^1]] = value;
    }

    /// <summary>A name not yet taken: the name itself, else numbered from 2.</summary>
    public static string FindFreeName(string name, Func<string, bool> isTaken)
    {
        string candidate = name;
        for (int number = 2; isTaken(candidate); number++)
        {
            candidate = $"{name} {number}";
        }

        return candidate;
    }
}
