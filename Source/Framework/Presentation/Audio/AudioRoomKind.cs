using System;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// How a room rings in scene files: <c>"audioRoom": { "wet": 0.3, "size": 0.5, "damping": 0.5, "mix": "Mix.Indoors" }</c>, beside a
/// <c>trigger</c> of a kind under <c>Room</c> that is the room itself; each value may be left out. Not saved: rooms do not change.
/// </summary>
internal sealed class AudioRoomKind : ComponentKind
{
    public const string Key = "audioRoom";

    private readonly RoomTable _rooms;
    private readonly TagRegistry _tags;
    private readonly Tag _indoors;

    public AudioRoomKind(RoomTable rooms, TagRegistry tags, Tag indoors)
        : base(Key, 51)
    {
        _rooms = rooms;
        _tags = tags;
        _indoors = indoors;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its audioRoom is not an object.");
                continue;
            }

            FieldReader fields = FieldReader.ForRow(row, this, context, i);

            float wet = fields.Number("wet"u8, 0.3f, 0, 1);
            float size = fields.Number("size"u8, 0.5f, 0, 1);
            float damping = fields.Number("damping"u8, 0.5f, 0, 1);
            Tag mix = fields.Tag("mix"u8, _tags);
            if (mix.IsNone)
            {
                mix = _indoors;
            }

            AudioRoom room = new AudioRoom(wet, size, damping, mix);
            _rooms.Set(entities[i], in room);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        AudioRoom room = new AudioRoom();
        _rooms.TryGet(entity, ref room);
        writer.WriteStartObject();
        writer.WriteNumber("wet", room.Wet);
        writer.WriteNumber("size", room.Size);
        writer.WriteNumber("damping", room.Damping);
        if (room.Mix != _indoors)
        {
            writer.WriteString("mix", _tags.GetName(room.Mix));
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _rooms.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _rooms.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _rooms.RemoveDestroyed(destroyed);
    }
}
