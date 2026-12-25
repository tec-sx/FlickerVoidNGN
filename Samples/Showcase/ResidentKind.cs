using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Samples.Showcase;

/// <summary>
/// The kind <c>"resident": { "places": [[-7, 0, 6], [-7, 6.3, 6]], "rest": 2, "camera": "&lt;id&gt;", "house": "&lt;id&gt;" }</c>
/// beside a <c>mover</c>: places in the world he walks between, how long he rests at each, the camera for which houses open over him,
/// and the house whose doors stand open for him; or <c>"resident": { "sits": "&lt;id&gt;", "looks": "&lt;id&gt;" }</c>: the prop or
/// the vehicle he sits in from the start, on the free seat nearest to him, and whom he looks at.
/// </summary>
public sealed class ResidentKind : ComponentKind
{
    private readonly EntityNames _names;
    private readonly List<Resident> _residents = new List<Resident>();

    public ResidentKind(EntityNames names)
        : base("resident", 60)
    {
        BelongsToWorld = true;
        _names = names;
        SetEntity("camera");
        SetEntity("house");
        SetEntity("sits");
        SetEntity("looks");
    }

    public List<Resident> Residents
    {
        get
        {
            return _residents;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        Span<float> numbers = stackalloc float[3];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            List<Vector3> places = new List<Vector3>();
            JsonElement list;
            if (fields.TryGetList("places"u8, out list))
            {
                foreach (JsonElement item in list.EnumerateArray())
                {
                    if (FieldReader.TryReadNumbers(item, numbers))
                    {
                        places.Add(new Vector3(numbers));
                    }
                    else
                    {
                        fields.Tell("places"u8, "have one that is not three numbers, so it is left out.");
                    }
                }
            }

            float rest = fields.Number("rest"u8, 2, 0, 600);
            bool missing;
            Entity camera = fields.Reference("camera"u8, out missing);
            Entity house = fields.Reference("house"u8, out missing);
            Entity sits = fields.Reference("sits"u8, out missing);
            Entity looks = fields.Reference("looks"u8, out missing);
            fields.TellUnread();
            Vector3[] array = places.ToArray();
            Resident resident = new Resident(entities[i], array, rest, camera, house, sits, looks);
            Remove(entities[i]);
            _residents.Add(resident);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        Resident resident = _residents[Find(entity)];
        writer.WriteStartObject();
        WriteReference(writer, "sits", resident.Sits);
        WriteReference(writer, "looks", resident.Looks);
        writer.WriteStartArray("places");
        for (int i = 0; i < resident.Places.Length; i++)
        {
            Vector3 place = resident.Places[i];
            writer.WriteStartArray();
            writer.WriteNumberValue(place.X);
            writer.WriteNumberValue(place.Y);
            writer.WriteNumberValue(place.Z);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteNumber("rest", resident.RestSeconds);
        WriteReference(writer, "camera", resident.Camera);
        WriteReference(writer, "house", resident.House);
        writer.WriteEndObject();
    }

    private void WriteReference(Utf8JsonWriter writer, string key, Entity entity)
    {
        if (!entity.IsNone)
        {
            EntityId id = _names.GetId(entity);
            writer.WriteString(key, id.ToString());
        }
    }

    public override bool Has(Entity entity)
    {
        return Find(entity) >= 0;
    }

    public override void Remove(Entity entity)
    {
        int at = Find(entity);
        if (at >= 0)
        {
            _residents.RemoveAt(at);
        }
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    private int Find(Entity entity)
    {
        for (int i = 0; i < _residents.Count; i++)
        {
            if (_residents[i].Entity == entity)
            {
                return i;
            }
        }

        return -1;
    }
}
