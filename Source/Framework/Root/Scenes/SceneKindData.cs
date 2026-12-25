using System.Text.Json;

namespace Straylight.Framework.Scenes;

/// <summary>One kind's share of a scene file: which entries carry it, by their place in the file, and their rows.</summary>
public readonly struct SceneKindData
{
    public readonly string Kind;
    public readonly int[] Entities;
    public readonly JsonElement[] Data;

    public SceneKindData(string kind, int[] entities, JsonElement[] data)
    {
        Kind = kind;
        Entities = entities;
        Data = data;
    }
}
