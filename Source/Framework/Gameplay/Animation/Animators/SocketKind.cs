using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// Sockets in scene files: <c>"socket": { "joint": "hand_r", "carrier": "00000000000000a1", "offset": [0, 0.05, 0], "rotation": [0, 0, 0, 1] }</c>,
/// the carrier's id left out for the entity's parent, the offset in the joint's frame. Not saved: a socket's place comes from its
/// carrier's pose each frame.
/// </summary>
internal sealed class SocketKind : ComponentKind
{
    public const string Key = "socket";

    private readonly SocketTable _sockets;
    private readonly EntityNames _names;

    public SocketKind(SocketTable sockets, EntityNames names)
        : base(Key, 31)
    {
        SetEntity("carrier");
        _sockets = sockets;
        _names = names;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its socket is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            string joint = fields.Text("joint"u8, "");
            if (joint.Length == 0)
            {
                context.Problem(i, "its socket names no joint.");
                continue;
            }

            Entity carrier = Entity.None;
            EntityId id = fields.Id("carrier"u8);
            if (!id.IsNone)
            {
                carrier = context.Resolve(i, id);
                if (carrier.IsNone)
                {
                    context.Problem(i, "its socket's carrier " + id.ToString() + " is not loaded.");
                    continue;
                }
            }

            Vector3 offset = fields.Vector("offset"u8, Vector3.Zero);
            Quaternion turn = fields.Rotation("rotation"u8, Quaternion.Identity);
            _sockets.Add(entities[i], carrier, joint, offset, turn);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("joint", _sockets.GetJoint(entity));
        Entity carrier = _sockets.GetCarrier(entity);
        if (!carrier.IsNone)
        {
            EntityId id = _names.GetId(carrier);
            writer.WriteString("carrier", id.ToString());
        }

        AnimationScenes.WriteVector(writer, "offset", _sockets.GetOffset(entity));
        AnimationScenes.WriteRotation(writer, "rotation", _sockets.GetTurn(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _sockets.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _sockets.Remove(entity);
    }

    // The Animation Manager forgets destroyed entities in all its parts at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }
}
