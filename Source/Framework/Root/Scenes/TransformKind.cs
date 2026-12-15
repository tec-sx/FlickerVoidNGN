using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Scenes;

/// <summary>
/// The transforms' kind, read first: every entity of a scene has a place under its parent, at its parent's place when its entry
/// writes none. <c>"transform": { "position": [x, y, z], "rotation": [x, y, z, w], "scale": [x, y, z] }</c>, each part optional,
/// a scale also as one number. Saves keep the places that were set while playing.
/// </summary>
public sealed class TransformKind : ComponentKind
{
    private readonly TransformManager _transforms;

    public TransformKind(TransformManager transforms)
        : base(SceneFile.TransformKey, 0)
    {
        _transforms = transforms;
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Transform local;
            if (!context.TryGetPlace(i, out local))
            {
                local = ReadPlace(data[i], context, i);
            }

            Entity parent = context.GetParent(i);
            if (!parent.IsNone && !_transforms.Has(parent))
            {
                context.Problem(i, "its parent has no place; it is placed at the top.");
                parent = Entity.None;
            }

            _transforms.Add(entities[i], local, parent);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        Transform local = _transforms.GetLocal(entity);
        writer.WriteStartObject();
        writer.WriteStartArray("position");
        writer.WriteNumberValue(local.Position.X);
        writer.WriteNumberValue(local.Position.Y);
        writer.WriteNumberValue(local.Position.Z);
        writer.WriteEndArray();
        writer.WriteStartArray("rotation");
        writer.WriteNumberValue(local.Rotation.X);
        writer.WriteNumberValue(local.Rotation.Y);
        writer.WriteNumberValue(local.Rotation.Z);
        writer.WriteNumberValue(local.Rotation.W);
        writer.WriteEndArray();
        writer.WriteStartArray("scale");
        writer.WriteNumberValue(local.Scale.X);
        writer.WriteNumberValue(local.Scale.Y);
        writer.WriteNumberValue(local.Scale.Z);
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _transforms.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _transforms.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _transforms.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_transforms.Has(entity) || !_transforms.WasChanged(entity))
            {
                continue;
            }

            Transform local = _transforms.GetLocal(entity);
            Entity parent = _transforms.GetParent(entity);
            writer.Write(names.GetId(entity));
            writer.Write(names.GetId(parent));
            WritePlace(writer, local);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        List<Entity> moved = new List<Entity>();
        List<Entity> parents = new List<Entity>();
        List<Transform> places = new List<Transform>();
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            EntityId parentId = reader.ReadId();
            Transform local = ReadPlace(ref reader);
            Entity entity = names.Find(id);
            if (entity.IsNone || !_transforms.Has(entity))
            {
                continue;
            }

            Entity parent = names.Find(parentId);
            if (!parent.IsNone && !_transforms.Has(parent))
            {
                parent = Entity.None;
            }

            moved.Add(entity);
            parents.Add(parent);
            places.Add(local);
        }

        // Every changed parent is let go first, so hanging them again never meets a loop of the old tree.
        for (int i = 0; i < moved.Count; i++)
        {
            if (_transforms.GetParent(moved[i]) != parents[i])
            {
                _transforms.SetParent(moved[i], Entity.None);
            }
        }

        for (int i = 0; i < moved.Count; i++)
        {
            if (_transforms.GetParent(moved[i]) != parents[i])
            {
                _transforms.SetParent(moved[i], parents[i]);
            }

            _transforms.SetLocal(moved[i], places[i]);
        }
    }

    internal static void WritePlace(SaveWriter writer, in Transform place)
    {
        writer.Write(place.Position.X);
        writer.Write(place.Position.Y);
        writer.Write(place.Position.Z);
        writer.Write(place.Rotation.X);
        writer.Write(place.Rotation.Y);
        writer.Write(place.Rotation.Z);
        writer.Write(place.Rotation.W);
        writer.Write(place.Scale.X);
        writer.Write(place.Scale.Y);
        writer.Write(place.Scale.Z);
    }

    internal static Transform ReadPlace(ref SaveReader reader)
    {
        Transform place = new Transform();
        float x = reader.ReadNumber();
        float y = reader.ReadNumber();
        float z = reader.ReadNumber();
        place.Position = new Vector3(x, y, z);
        float rx = reader.ReadNumber();
        float ry = reader.ReadNumber();
        float rz = reader.ReadNumber();
        float rw = reader.ReadNumber();
        place.Rotation = new Quaternion(rx, ry, rz, rw);
        float sx = reader.ReadNumber();
        float sy = reader.ReadNumber();
        float sz = reader.ReadNumber();
        place.Scale = new Vector3(sx, sy, sz);
        return place;
    }

    private static Transform ReadPlace(JsonElement data, SceneContext context, int row)
    {
        Transform place = Transform.Identity;
        if (data.ValueKind == JsonValueKind.Undefined || data.ValueKind == JsonValueKind.Null)
        {
            return place;
        }

        if (data.ValueKind != JsonValueKind.Object)
        {
            context.Problem(row, "its transform is not an object.");
            return place;
        }

        Span<float> numbers = stackalloc float[4];
        JsonElement part;
        if (data.TryGetProperty("position"u8, out part))
        {
            if (ReadNumbers(part, numbers.Slice(0, 3)))
            {
                place.Position = new Vector3(numbers[0], numbers[1], numbers[2]);
            }
            else
            {
                context.Problem(row, "its position is not three numbers.");
            }
        }

        if (data.TryGetProperty("rotation"u8, out part))
        {
            if (ReadNumbers(part, numbers))
            {
                place.Rotation = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
            }
            else
            {
                context.Problem(row, "its rotation is not four numbers (x, y, z, w).");
            }
        }

        if (data.TryGetProperty("scale"u8, out part))
        {
            if (part.ValueKind == JsonValueKind.Number)
            {
                float uniform = part.GetSingle();
                place.Scale = new Vector3(uniform, uniform, uniform);
            }
            else if (ReadNumbers(part, numbers.Slice(0, 3)))
            {
                place.Scale = new Vector3(numbers[0], numbers[1], numbers[2]);
            }
            else
            {
                context.Problem(row, "its scale is not a number or three numbers.");
            }
        }

        return place;
    }

    private static bool ReadNumbers(JsonElement array, Span<float> numbers)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int i = 0;
        foreach (JsonElement number in array.EnumerateArray())
        {
            if (number.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[i] = number.GetSingle();
            i++;
        }

        return true;
    }
}
