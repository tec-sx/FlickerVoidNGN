using System;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Framework.Entities;

/// <summary>
/// A kind over a <see cref="ComponentTable{T}"/>, read and written through source-generated JSON information, so a kit declares a
/// simple component in one line.
/// </summary>
public sealed class ComponentKind<T> : ComponentKind where T : struct
{
    private readonly JsonTypeInfo<T> _json;
    private readonly ComponentTable<T> _table;

    public ComponentKind(string name, JsonTypeInfo<T> json, ComponentTable<T> table, int order = 100)
        : base(name, order)
    {
        _json = json;
        _table = table;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            T value = data[i].Deserialize(_json);
            _table.Add(entities[i]) = value;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        JsonSerializer.Serialize(writer, _table.Get(entity), _json);
    }

    public override bool Has(Entity entity)
    {
        return _table.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _table.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _table.Remove(destroyed[i]);
        }
    }
}
