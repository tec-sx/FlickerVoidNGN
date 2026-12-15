using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Interface.UI.Stages;

/// <summary>
/// Turntables in scene files: <c>"turntable": { "speed": 20, "dragSpeed": 0.5 }</c>, degrees a second and a unit dragged, each 0
/// when left out. Only a stage turns them.
/// </summary>
internal sealed class TurntableKind : ComponentKind
{
    public const string Key = "turntable";

    private readonly ComponentTable<Turntable> _turntables;

    public TurntableKind(ComponentTable<Turntable> turntables)
        : base(Key, 90)
    {
        _turntables = turntables;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its turntable is not an object.");
                continue;
            }

            ref Turntable turntable = ref _turntables.Add(entities[i]);
            turntable.Speed = ReadNumber(row, "speed"u8);
            turntable.DragSpeed = ReadNumber(row, "dragSpeed"u8);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref Turntable turntable = ref _turntables.Get(entity);
        writer.WriteStartObject();
        if (turntable.Speed != 0)
        {
            writer.WriteNumber("speed", turntable.Speed);
        }

        if (turntable.DragSpeed != 0)
        {
            writer.WriteNumber("dragSpeed", turntable.DragSpeed);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _turntables.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _turntables.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            _turntables.Remove(destroyed[i]);
        }
    }

    private static float ReadNumber(JsonElement row, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return 0;
    }
}
