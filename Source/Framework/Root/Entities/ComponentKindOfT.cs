using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Entities;

/// <summary>
/// A kind over a <see cref="ComponentTable{T}"/>, read, written and saved through source-generated JSON information, so a kit
/// declares a simple component in one line.
/// </summary>
public class ComponentKind<T> : ComponentKind where T : struct
{
    private readonly JsonTypeInfo<T> _json;
    private readonly ComponentTable<T> _table;
    private readonly bool _saved;

    /// <param name="saved">Whether saves keep the rows: every row of a saved scene is written whole, as JSON.</param>
    public ComponentKind(string name, JsonTypeInfo<T> json, ComponentTable<T> table, int order = 100, bool saved = false)
        : base(name, order)
    {
        _json = json;
        _table = table;
        _saved = saved;
    }

    public override bool IsSaved
    {
        get
        {
            return _saved;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            T value;
            try
            {
                value = JsonFiles.Read(data[i], _json);
            }
            catch (JsonException exception)
            {
                context.Problem(i, Name + ": " + exception.Message);
                continue;
            }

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

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        Utf8JsonWriter json = new Utf8JsonWriter(writer);
        try
        {
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                int row;
                if (!_table.TryGetRow(entity, out row))
                {
                    continue;
                }

                EntityId id = names.GetId(entity);
                writer.Write(id);
                int block = writer.BeginBlock();
                JsonSerializer.Serialize(json, _table.Rows[row], _json);
                json.Flush();
                json.Reset();
                writer.EndBlock(block);
            }
        }
        finally
        {
            json.Dispose();
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        HashSet<Entity> kept = new HashSet<Entity>();
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            ReadOnlySpan<byte> bytes = reader.ReadBytes();
            Entity entity = names.Find(id);
            if (entity.IsNone)
            {
                continue;
            }

            Utf8JsonReader json = new Utf8JsonReader(bytes);
            T value = JsonSerializer.Deserialize(ref json, _json);
            if (_table.Has(entity))
            {
                _table.Get(entity) = value;
            }
            else
            {
                _table.Add(entity) = value;
            }

            kept.Add(entity);
        }

        for (int i = 0; i < entities.Length; i++)
        {
            if (!kept.Contains(entities[i]))
            {
                _table.Remove(entities[i]);
            }
        }
    }
}
