using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Navigation.Movers;

/// <summary>
/// Movers in scene files: <c>"mover": { "speed": 1.4, "runSpeed": 2.8, "turnSpeed": 360, "groundOffset": 0.9, "rootMotion": false }</c>,
/// the turn speed in degrees a second; all may be left out (walking at 1.4, running at twice the walk). Read after bodies, so a
/// mover's kinematic body is there. Saves keep what each busy mover was doing and where to; a save laid back stands every mover
/// where its transform is and lets the walkers find their ways again.
/// </summary>
internal sealed class MoverKind : ComponentKind
{
    public const string Key = "mover";

    private const float LeastSpeed = 0.01f;
    private const float MostSpeed = 100;

    private readonly MoverTable _movers;

    public MoverKind(MoverTable movers)
        : base(Key, 20)
    {
        BelongsToWorld = true;
        SetRange("speed", LeastSpeed, MostSpeed);
        SetRange("runSpeed", LeastSpeed, MostSpeed);
        SetRange("turnSpeed", 0, 36000);
        SetRange("groundOffset", -MostSpeed, MostSpeed);
        SetDefaults("{ \"speed\": 1.4, \"runSpeed\": 2.8, \"turnSpeed\": 360, \"groundOffset\": 0, \"rootMotion\": false }");
        _movers = movers;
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
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            float speed = fields.Number("speed"u8, 1.4f);
            MoverDescription description = MoverDescription.Of(speed);
            description.RunSpeed = fields.Number("runSpeed"u8, description.RunSpeed);
            float turnDegrees = NavigationScenes.ToDegrees(description.TurnSpeed);
            turnDegrees = fields.Number("turnSpeed"u8, turnDegrees);
            description.TurnSpeed = NavigationScenes.ToRadians(turnDegrees);
            description.GroundOffset = fields.Number("groundOffset"u8, 0);
            description.UsesRootMotion = fields.Switch("rootMotion"u8, false);
            try
            {
                _movers.Add(entities[i], description);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        MoverDescription description = _movers.GetDescription(entity);
        writer.WriteStartObject();
        writer.WriteNumber("speed", description.Speed);
        writer.WriteNumber("runSpeed", description.RunSpeed);
        writer.WriteNumber("turnSpeed", NavigationScenes.ToDegrees(description.TurnSpeed));
        writer.WriteNumber("groundOffset", description.GroundOffset);
        writer.WriteBoolean("rootMotion", description.UsesRootMotion);
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _movers.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _movers.Remove(entity);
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
            if (!_movers.Has(entity))
            {
                continue;
            }

            MoverStateType state;
            bool running;
            Vector3 destination;
            float near;
            Vector3 facePoint;
            Vector2 steer;
            _movers.Save(entity, out state, out running, out destination, out near, out facePoint, out steer);
            if (state == MoverStateType.Idle)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            writer.Write((byte)state);
            writer.Write(running);
            writer.Write(destination.X);
            writer.Write(destination.Y);
            writer.Write(destination.Z);
            writer.Write(near);
            writer.Write(facePoint.X);
            writer.Write(facePoint.Y);
            writer.Write(facePoint.Z);
            writer.Write(steer.X);
            writer.Write(steer.Y);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            if (_movers.Has(entities[i]))
            {
                _movers.Reset(entities[i]);
            }
        }

        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            MoverStateType state = (MoverStateType)reader.ReadByte();
            bool running = reader.ReadBool();
            Vector3 destination = new Vector3(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
            float near = reader.ReadNumber();
            Vector3 facePoint = new Vector3(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
            Vector2 steer = new Vector2(reader.ReadNumber(), reader.ReadNumber());
            Entity entity = names.Find(id);
            if (entity.IsNone || !_movers.Has(entity))
            {
                continue;
            }

            _movers.Restore(entity, state, running, destination, near, facePoint, steer);
        }
    }
}
