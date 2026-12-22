using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>A row in no table, as nobody declared its kind or its kind refused it: kept as read, so a save of the scene writes it back untouched.</summary>
internal readonly struct KeptRow
{
    public readonly EntityId Entity;
    public readonly string Kind;
    public readonly JsonElement Data;

    public KeptRow(EntityId entity, string kind, JsonElement data)
    {
        Entity = entity;
        Kind = kind;
        Data = data;
    }
}
