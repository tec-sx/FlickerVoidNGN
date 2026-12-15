using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Booms in scene files: <c>"boom": { "target": "&lt;id&gt;", "offset": [0, 1.5, 0], "length": 4, "yaw": 0, "pitch": 20,
/// "turnsWithTarget": false, "minPitch": -80, "maxPitch": 80, "radius": 0.2, "layers": ["static"], "settle": 0, "turnSettle": 0,
/// "returnSettle": 0.3 }</c>, each value left out for its default (an empty list of layers never pulls the arm in). Saves keep the
/// turn and the length once code set them.
/// </summary>
internal sealed class BoomKind : ComponentKind
{
    public const string Key = "boom";

    /// <summary>The physics layers by name, in the order of their bits.</summary>
    private static readonly string[] LayerNames = new string[] { "static", "moving", "character", "debris" };

    private readonly BoomTable _booms;
    private readonly EntityNames _names;

    public BoomKind(BoomTable booms, EntityNames names)
        : base(Key, 62)
    {
        _booms = booms;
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
                context.Problem(i, "its boom is not an object.");
                continue;
            }

            bool missing;
            Entity target = DirectionReading.ReadEntity(row, "target"u8, context, i, Key, out missing);
            if (missing)
            {
                continue;
            }

            BoomDescription description = BoomDescription.Of(target);
            description.Offset = DirectionReading.ReadVector(row, "offset"u8, description.Offset);
            description.Length = DirectionReading.ReadNumber(row, "length"u8, description.Length, 0, float.MaxValue);
            description.Yaw = DirectionReading.ReadNumber(row, "yaw"u8, description.Yaw);
            description.TurnsWithTarget = DirectionReading.ReadSwitch(row, "turnsWithTarget"u8, false);
            description.MinPitch = DirectionReading.ReadNumber(row, "minPitch"u8, description.MinPitch, -90, 90);
            description.MaxPitch = DirectionReading.ReadNumber(row, "maxPitch"u8, description.MaxPitch, description.MinPitch, 90);
            description.Pitch = DirectionReading.ReadNumber(row, "pitch"u8, description.Pitch, description.MinPitch, description.MaxPitch);
            description.Radius = DirectionReading.ReadNumber(row, "radius"u8, description.Radius, 0, float.MaxValue);
            description.Settle = DirectionReading.ReadNumber(row, "settle"u8, 0, 0, float.MaxValue);
            description.TurnSettle = DirectionReading.ReadNumber(row, "turnSettle"u8, 0, 0, float.MaxValue);
            description.ReturnSettle = DirectionReading.ReadNumber(row, "returnSettle"u8, description.ReturnSettle, 0, float.MaxValue);
            JsonElement layers;
            if (DirectionReading.IsArray(row, "layers"u8, out layers))
            {
                description.Layers = ReadLayers(layers, context, i);
            }

            _booms.Add(entities[i], in description);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        ref readonly BoomDescription description = ref _booms.GetDescription(entity);
        BoomDescription defaults = BoomDescription.Of(Entity.None);
        writer.WriteStartObject();
        DirectionReading.WriteEntity(writer, "target", description.Target, _names);
        if (description.Offset != defaults.Offset)
        {
            DirectionReading.WriteVector(writer, "offset", description.Offset);
        }

        WriteNumber(writer, "length", description.Length, defaults.Length);
        WriteNumber(writer, "yaw", description.Yaw, defaults.Yaw);
        WriteNumber(writer, "pitch", description.Pitch, defaults.Pitch);
        if (description.TurnsWithTarget)
        {
            writer.WriteBoolean("turnsWithTarget", true);
        }

        WriteNumber(writer, "minPitch", description.MinPitch, defaults.MinPitch);
        WriteNumber(writer, "maxPitch", description.MaxPitch, defaults.MaxPitch);
        WriteNumber(writer, "radius", description.Radius, defaults.Radius);
        if (description.Layers.Bits != defaults.Layers.Bits)
        {
            writer.WriteStartArray("layers");
            for (int layer = 0; layer < LayerNames.Length; layer++)
            {
                PhysicsLayerType type = (PhysicsLayerType)layer;
                if (description.Layers.Has(type))
                {
                    writer.WriteStringValue(LayerNames[layer]);
                }
            }

            writer.WriteEndArray();
        }

        WriteNumber(writer, "settle", description.Settle, defaults.Settle);
        WriteNumber(writer, "turnSettle", description.TurnSettle, defaults.TurnSettle);
        WriteNumber(writer, "returnSettle", description.ReturnSettle, defaults.ReturnSettle);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _booms.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _booms.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _booms.RemoveDestroyed(destroyed);
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_booms.Has(entity) || !_booms.WasChanged(entity))
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write(_booms.GetYaw(entity));
            writer.Write(_booms.GetPitch(entity));
            writer.Write(_booms.GetLength(entity));
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            float yaw = reader.ReadNumber();
            float pitch = reader.ReadNumber();
            float length = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !_booms.Has(entity))
            {
                continue;
            }

            _booms.SetTurn(entity, yaw, pitch);
            _booms.SetLength(entity, length);
            _booms.Snap(entity);
        }
    }

    private static LayerMask ReadLayers(JsonElement list, SceneContext context, int row)
    {
        uint bits = 0;
        foreach (JsonElement item in list.EnumerateArray())
        {
            string name = "";
            if (item.ValueKind == JsonValueKind.String)
            {
                name = item.GetString()!;
            }

            int found = -1;
            for (int layer = 0; layer < LayerNames.Length; layer++)
            {
                if (string.Equals(name, LayerNames[layer], StringComparison.OrdinalIgnoreCase))
                {
                    found = layer;
                }
            }

            if (found < 0)
            {
                context.Problem(row, "its boom names a layer " + name + ", none of static, moving, character and debris, so it is left out.");
                continue;
            }

            bits |= 1u << found;
        }

        return new LayerMask(bits);
    }

    private static void WriteNumber(Utf8JsonWriter writer, string name, float value, float fallback)
    {
        if (value != fallback)
        {
            writer.WriteNumber(name, value);
        }
    }
}
