using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// Where things are reached from, in scene files, in the thing's own space: <c>"reach": { "point": [0, 1, 0.05], "span": 0.2,
/// "face": [0, 0, 1], "twoSided": true, "stand": [0, 0, 0.6], "sweep": { "pivot": [-0.45, 0, 0], "radius": 0.9, "front": true },
/// "places": { "Handle": { "position": [0.4, 1, 0.05], "rotation": [0, 0, 0, 1] } } }</c>; all may be left out (the point at the
/// origin, faced from any side, no spot to stand on, no sweep). Not saved.
/// </summary>
internal sealed class ReachKind : ComponentKind
{
    public const string Key = "reach";

    private readonly ReachTable _reaches;

    public ReachKind(ReachTable reaches)
        : base(Key, 32)
    {
        _reaches = reaches;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its reach is not an object.");
                continue;
            }

            ReachPoint point = new ReachPoint();
            point.Point = AnimationScenes.ReadVector(row, "point"u8, Vector3.Zero);
            point.Span = AnimationScenes.ReadNumber(row, "span"u8, 0);
            point.Face = AnimationScenes.ReadVector(row, "face"u8, Vector3.Zero);
            point.TwoSided = AnimationScenes.ReadSwitch(row, "twoSided"u8, false);
            JsonElement stand;
            if (row.TryGetProperty("stand"u8, out stand))
            {
                point.HasStand = true;
                point.Stand = AnimationScenes.ReadVector(row, "stand"u8, Vector3.Zero);
            }

            JsonElement sweep;
            if (row.TryGetProperty("sweep"u8, out sweep) && sweep.ValueKind == JsonValueKind.Object)
            {
                point.HasSweep = true;
                point.Pivot = AnimationScenes.ReadVector(sweep, "pivot"u8, Vector3.Zero);
                point.Radius = AnimationScenes.ReadNumber(sweep, "radius"u8, 0);
                point.SweepsFront = AnimationScenes.ReadSwitch(sweep, "front"u8, true);
            }

            ReachPlace[] places = ReadPlaces(row);
            _reaches.Add(entities[i], in point, places);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ReachPoint point;
        _reaches.TryGet(entity, out point);
        writer.WriteStartObject();
        AnimationScenes.WriteVector(writer, "point", point.Point);
        writer.WriteNumber("span", point.Span);
        AnimationScenes.WriteVector(writer, "face", point.Face);
        writer.WriteBoolean("twoSided", point.TwoSided);
        if (point.HasStand)
        {
            AnimationScenes.WriteVector(writer, "stand", point.Stand);
        }

        if (point.HasSweep)
        {
            writer.WriteStartObject("sweep");
            AnimationScenes.WriteVector(writer, "pivot", point.Pivot);
            writer.WriteNumber("radius", point.Radius);
            writer.WriteBoolean("front", point.SweepsFront);
            writer.WriteEndObject();
        }

        ReadOnlySpan<ReachPlace> places = _reaches.GetPlaces(entity);
        writer.WriteStartObject("places");
        for (int i = 0; i < places.Length; i++)
        {
            writer.WriteStartObject(places[i].Name);
            AnimationScenes.WriteVector(writer, "position", places[i].Position);
            AnimationScenes.WriteRotation(writer, "rotation", places[i].Rotation);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _reaches.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _reaches.Remove(entity);
    }

    // The Animation Manager forgets destroyed entities in all its parts at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    private static ReachPlace[] ReadPlaces(JsonElement row)
    {
        JsonElement data;
        if (!row.TryGetProperty("places"u8, out data) || data.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<ReachPlace>();
        }

        List<ReachPlace> places = new List<ReachPlace>();
        foreach (JsonProperty property in data.EnumerateObject())
        {
            if (property.Value.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            ReachPlace place = new ReachPlace();
            place.Name = property.Name;
            place.Position = AnimationScenes.ReadVector(property.Value, "position"u8, Vector3.Zero);
            place.Rotation = AnimationScenes.ReadRotation(property.Value, "rotation"u8);
            places.Add(place);
        }

        return places.ToArray();
    }
}
