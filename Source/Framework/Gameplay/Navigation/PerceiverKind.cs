using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// Perceivers in scene files: <c>"perceiver": { "sightRange": 10, "sightAngle": 120, "hearingRange": 15, "eyeHeight": 1.6,
/// "lineOfSight": true, "interval": 0.2 }</c>, the angle in degrees; all may be left out. Saves keep what each perceiver saw, so a
/// save laid back tells nothing new until a look finds a change.
/// </summary>
internal sealed class PerceiverKind : ComponentKind
{
    public const string Key = "perceiver";

    /// <summary>The farthest a perceiver sees or hears, in metres: a look visits every grid cell within its range.</summary>
    public const float MostRange = 200;

    private readonly PerceptionTable _perception;

    public PerceiverKind(PerceptionTable perception)
        : base(Key, 20)
    {
        _perception = perception;
        SetRange("sightRange", 0, MostRange);
        SetRange("sightAngle", 0, 360);
        SetRange("hearingRange", 0, MostRange);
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
                context.Problem(i, "its perceiver is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            PerceiverDescription description = PerceiverDescription.Default();
            description.SightRange = fields.Number("sightRange"u8, description.SightRange);
            float angle = NavigationScenes.ToDegrees(description.SightAngle);
            angle = fields.Number("sightAngle"u8, angle);
            description.SightAngle = NavigationScenes.ToRadians(angle);
            description.HearingRange = fields.Number("hearingRange"u8, description.HearingRange);
            description.EyeHeight = fields.Number("eyeHeight"u8, description.EyeHeight);
            description.NeedsLineOfSight = fields.Switch("lineOfSight"u8, description.NeedsLineOfSight);
            description.Interval = fields.Number("interval"u8, description.Interval);
            try
            {
                _perception.AddPerceiver(entities[i], description);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        PerceiverDescription description = _perception.GetPerceiver(entity);
        writer.WriteStartObject();
        writer.WriteNumber("sightRange", description.SightRange);
        writer.WriteNumber("sightAngle", NavigationScenes.ToDegrees(description.SightAngle));
        writer.WriteNumber("hearingRange", description.HearingRange);
        writer.WriteNumber("eyeHeight", description.EyeHeight);
        writer.WriteBoolean("lineOfSight", description.NeedsLineOfSight);
        writer.WriteNumber("interval", description.Interval);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _perception.IsPerceiver(entity);
    }

    public override void Remove(Entity entity)
    {
        _perception.RemovePerceiver(entity);
    }

    // The Navigation Manager forgets destroyed entities in all its parts at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_perception.IsPerceiver(entity))
            {
                continue;
            }

            ReadOnlySpan<Entity> seen = _perception.GetSeen(entity);
            if (seen.Length == 0)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(seen.Length);
            for (int s = 0; s < seen.Length; s++)
            {
                writer.Write(names.GetId(seen[s]));
            }
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            if (_perception.IsPerceiver(entities[i]))
            {
                _perception.SetSeen(entities[i], ReadOnlySpan<Entity>.Empty);
            }
        }

        Span<Entity> seen = stackalloc Entity[64];
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            int count = reader.ReadInt();
            int kept = 0;
            for (int s = 0; s < count; s++)
            {
                Entity target = names.Find(reader.ReadId());
                if (!target.IsNone && kept < seen.Length && _perception.IsPerceivable(target))
                {
                    seen[kept] = target;
                    kept++;
                }
            }

            Entity entity = names.Find(id);
            if (entity.IsNone || !_perception.IsPerceiver(entity))
            {
                continue;
            }

            _perception.SetSeen(entity, seen.Slice(0, kept));
        }
    }
}
