using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Scenes;

/// <summary>A row of a kind nobody declared, kept as read so the editor writes it back untouched.</summary>
internal readonly struct UnknownRow
{
    public readonly EntityId Entity;
    public readonly string Kind;
    public readonly JsonElement Data;

    public UnknownRow(EntityId entity, string kind, JsonElement data)
    {
        Entity = entity;
        Kind = kind;
        Data = data;
    }
}
