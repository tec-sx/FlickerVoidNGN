using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Presentation.Environment;

/// <summary>
/// A scene's day in its file: <c>"sceneEnvironment": { "environment": "Environments/Yard.slenv", "speed": 60, "startHour": 18, "startDay": 1,
/// "latitude": 45, "north": 0, "declination": 0 }</c>. As its scene plays the day's light is drawn from the file along the sun's
/// path of the place (latitude in degrees north; north the way north lies, degrees turned clockwise seen from above from -Z;
/// the sun's declination), the world clock runs at its speed (game hours to a real hour, 0 holding it), and a clock no scene or
/// save has set yet starts at its hour of its start day (1 unless given; the moon's age follows the day, so day 1 has a new moon). It activates while editing too, so the editor shows the day's light. When no scene with one plays, the day has no light of its own. Not saved: the
/// clock keeps its own time.
/// </summary>
internal sealed class SceneEnvironmentKind : ComponentKind
{
    public const string Key = "sceneEnvironment";

    private readonly DayLight? _light;
    private readonly WorldClock _clock;
    private readonly EntityMap _map = new EntityMap(4);
    private Row[] _rows;
    private int _active;

    public SceneEnvironmentKind(DayLight? light, WorldClock clock)
        : base(Key, 53)
    {
        _light = light;
        _clock = clock;
        _rows = new Row[_map.Capacity];
        ActivatesWhileEditing = true;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement item = data[i];
            if (item.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its sceneEnvironment is not an object.");
                continue;
            }

            Row row = new Row();
            row.Path = EnvironmentReading.ReadText(item, "environment"u8, "");
            row.Speed = EnvironmentReading.ReadNumber(item, "speed"u8, 0, 0, float.MaxValue);
            row.StartHour = EnvironmentReading.ReadNumber(item, "startHour"u8, 12, 0, 23.999f);
            float startDay = EnvironmentReading.ReadNumber(item, "startDay"u8, 1, 1, 100000);
            row.StartDay = (int)startDay;
            float latitude = EnvironmentReading.ReadNumber(item, "latitude"u8, 45, -90, 90);
            float north = EnvironmentReading.ReadNumber(item, "north"u8, 0, -360, 360);
            float declination = EnvironmentReading.ReadNumber(item, "declination"u8, 0, -23.44f, 23.44f);
            row.Sun = new SunPath(latitude, north, declination);
            Entity entity = entities[i];
            Remove(entity);
            int at = _map.Add(entity);
            if (at == _rows.Length)
            {
                Array.Resize(ref _rows, _rows.Length * 2);
            }

            _rows[at] = row;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        int at = _map.GetRow(entity);
        writer.WriteStartObject();
        if (at >= 0)
        {
            Row row = _rows[at];
            if (row.Path.Length > 0)
            {
                writer.WriteString("environment", row.Path);
            }

            writer.WriteNumber("speed", row.Speed);
            writer.WriteNumber("startHour", row.StartHour);
            writer.WriteNumber("startDay", row.StartDay);
            writer.WriteNumber("latitude", row.Sun.Latitude);
            writer.WriteNumber("north", row.Sun.North);
            writer.WriteNumber("declination", row.Sun.Declination);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        int at;
        int moved;
        if (!_map.Remove(entity, out at, out moved))
        {
            return;
        }

        if (_rows[at].Active)
        {
            Leave();
        }

        _rows[at] = _rows[moved];
        _rows[moved] = default;
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_map.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public override void Activate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at = _map.GetRow(entities[i]);
            if (at < 0 || _rows[at].Active)
            {
                continue;
            }

            ref Row row = ref _rows[at];
            row.Active = true;
            _active++;
            _clock.Speed = row.Speed;
            if (_clock.Day == 0 && _clock.Hour == 0)
            {
                _clock.Set(row.StartDay, row.StartHour);
            }

            if (_light is not null)
            {
                _light.Set(row.Path);
                _light.SetSunPath(in row.Sun);
            }
        }
    }

    public override void Deactivate(ReadOnlySpan<Entity> entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            int at = _map.GetRow(entities[i]);
            if (at < 0 || !_rows[at].Active)
            {
                continue;
            }

            _rows[at].Active = false;
            Leave();
        }
    }

    private void Leave()
    {
        _active--;
        if (_active == 0 && _light is not null)
        {
            _light.Clear();
        }
    }

    private struct Row
    {
        public string Path;
        public float Speed;
        public float StartHour;
        public int StartDay;
        public SunPath Sun;
        public bool Active;
    }
}
