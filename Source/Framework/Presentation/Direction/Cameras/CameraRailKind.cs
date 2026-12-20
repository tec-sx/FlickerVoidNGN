using System;
using System.Text.Json;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Riders in scene files: <c>"cameraRail": { "rail": "&lt;id&gt;", "target": "&lt;id&gt;", "drive": "target", "distance": 0,
/// "ahead": 0, "look": "target", "lookOffset": [0, 1, 0], "settle": 0, "turnSettle": 0 }</c>; the rail is an entity with a rail,
/// the rest left out for its defaults (with a target it is driven by it and looks at it, without by distance and along the rail).
/// Saves keep a distance once code set it.
/// </summary>
internal sealed class CameraRailKind : ComponentKind
{
    public const string Key = "cameraRail";

    private readonly CameraRailTable _riders;
    private readonly RailTable _rails;
    private readonly EntityNames _names;

    public CameraRailKind(CameraRailTable riders, RailTable rails, EntityNames names)
        : base(Key, 63)
    {
        SetEntity("rail");
        SetEntity("target");
        SetChoices("drive", new string[] { "target", "distance" });
        SetChoices("look", new string[] { "target", "along", "none" });
        _riders = riders;
        _rails = rails;
        _names = names;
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
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its cameraRail is not an object.");
                continue;
            }

            bool missing;
            Entity rail = DirectionReading.ReadEntity(row, "rail"u8, context, i, Key, out missing);
            if (missing)
            {
                continue;
            }

            if (!_rails.Has(rail))
            {
                context.Problem(i, "its cameraRail names no entity with a rail.");
                continue;
            }

            Entity target = DirectionReading.ReadEntity(row, "target"u8, context, i, Key, out missing);
            if (missing)
            {
                continue;
            }

            CameraRailDescription description = CameraRailDescription.Of(rail, target);
            string drive = DirectionReading.ReadText(row, "drive"u8, "");
            if (string.Equals(drive, "target", StringComparison.OrdinalIgnoreCase))
            {
                description.Drive = CameraRailDriveType.Target;
            }
            else if (string.Equals(drive, "distance", StringComparison.OrdinalIgnoreCase))
            {
                description.Drive = CameraRailDriveType.Distance;
            }
            else if (drive.Length > 0)
            {
                context.Problem(i, "its cameraRail is driven by " + drive + ", not target or distance, so it keeps its default.");
            }

            string look = DirectionReading.ReadText(row, "look"u8, "");
            if (string.Equals(look, "target", StringComparison.OrdinalIgnoreCase))
            {
                description.Look = CameraRailLookType.Target;
            }
            else if (string.Equals(look, "along", StringComparison.OrdinalIgnoreCase))
            {
                description.Look = CameraRailLookType.Along;
            }
            else if (string.Equals(look, "none", StringComparison.OrdinalIgnoreCase))
            {
                description.Look = CameraRailLookType.None;
            }
            else if (look.Length > 0)
            {
                context.Problem(i, "its cameraRail looks " + look + ", not target, along or none, so it keeps its default.");
            }

            description.Distance = DirectionReading.ReadNumber(row, "distance"u8, 0);
            description.Ahead = DirectionReading.ReadNumber(row, "ahead"u8, 0);
            description.LookOffset = DirectionReading.ReadVector(row, "lookOffset"u8, description.LookOffset);
            description.Settle = DirectionReading.ReadNumber(row, "settle"u8, 0, 0, float.MaxValue);
            description.TurnSettle = DirectionReading.ReadNumber(row, "turnSettle"u8, 0, 0, float.MaxValue);
            _riders.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly CameraRailDescription description = ref _riders.GetDescription(entity);
        CameraRailDescription defaults = CameraRailDescription.Of(description.Rail, description.Target);
        writer.WriteStartObject();
        DirectionReading.WriteEntity(writer, "rail", description.Rail, _names);
        DirectionReading.WriteEntity(writer, "target", description.Target, _names);
        if (description.Drive != defaults.Drive)
        {
            if (description.Drive == CameraRailDriveType.Target)
            {
                writer.WriteString("drive", "target");
            }
            else
            {
                writer.WriteString("drive", "distance");
            }
        }

        if (description.Distance != 0)
        {
            writer.WriteNumber("distance", description.Distance);
        }

        if (description.Ahead != 0)
        {
            writer.WriteNumber("ahead", description.Ahead);
        }

        if (description.Look != defaults.Look)
        {
            switch (description.Look)
            {
                case CameraRailLookType.Target:
                    writer.WriteString("look", "target");
                    break;
                case CameraRailLookType.Along:
                    writer.WriteString("look", "along");
                    break;
                default:
                    writer.WriteString("look", "none");
                    break;
            }
        }

        if (description.LookOffset != defaults.LookOffset)
        {
            DirectionReading.WriteVector(writer, "lookOffset", description.LookOffset);
        }

        if (description.Settle != 0)
        {
            writer.WriteNumber("settle", description.Settle);
        }

        if (description.TurnSettle != 0)
        {
            writer.WriteNumber("turnSettle", description.TurnSettle);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _riders.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _riders.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _riders.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_riders.Has(entity) || !_riders.WasChanged(entity))
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(_riders.GetDistance(entity));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float distance = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !_riders.Has(entity))
            {
                continue;
            }

            _riders.SetDistance(entity, distance);
            _riders.Snap(entity);
        }
    }
}
