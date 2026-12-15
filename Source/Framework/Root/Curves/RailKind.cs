using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Curves;

/// <summary>
/// Rails in scene files: <c>"rail": { "points": [[0, 0, 0], [10, 0, 0], [10, 0, 10]], "closed": true }</c>, the points in the
/// entity's space and <c>closed</c> left out for an open rail. Read early, so what rides a rail finds it laid.
/// </summary>
public sealed class RailKind : ComponentKind
{
    public const string Key = "rail";

    private readonly RailTable _rails;
    private readonly List<Vector3> _points = new List<Vector3>();

    public RailKind(RailTable rails)
        : base(Key, 2)
    {
        _rails = rails;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its rail is not an object.");
                continue;
            }

            JsonElement points;
            if (!row.TryGetProperty("points"u8, out points) || points.ValueKind != JsonValueKind.Array)
            {
                context.Problem(i, "its rail has no list of points.");
                continue;
            }

            if (!ReadPoints(points))
            {
                context.Problem(i, "its rail's points are not each three numbers.");
                continue;
            }

            if (_points.Count == 0)
            {
                context.Problem(i, "its rail has no points.");
                continue;
            }

            bool closed = false;
            JsonElement value;
            if (row.TryGetProperty("closed"u8, out value) && value.ValueKind == JsonValueKind.True)
            {
                closed = true;
            }

            Vector3[] read = _points.ToArray();
            _rails.Add(entities[i], new Rail(read, closed));
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        Rail rail = _rails.Get(entity)!;
        writer.WriteStartObject();
        writer.WritePropertyName("points"u8);
        writer.WriteStartArray();
        for (int i = 0; i < rail.PointCount; i++)
        {
            Vector3 point = rail.GetPointAt(i);
            writer.WriteStartArray();
            writer.WriteNumberValue(point.X);
            writer.WriteNumberValue(point.Y);
            writer.WriteNumberValue(point.Z);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        if (rail.IsClosed)
        {
            writer.WriteBoolean("closed"u8, true);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _rails.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _rails.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _rails.RemoveDestroyed(destroyed);
    }

    private bool ReadPoints(JsonElement points)
    {
        _points.Clear();
        foreach (JsonElement point in points.EnumerateArray())
        {
            if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() != 3)
            {
                return false;
            }

            float x;
            float y;
            float z;
            if (!point[0].TryGetSingle(out x) || !point[1].TryGetSingle(out y) || !point[2].TryGetSingle(out z))
            {
                return false;
            }

            _points.Add(new Vector3(x, y, z));
        }

        return true;
    }
}
