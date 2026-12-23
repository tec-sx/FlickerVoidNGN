using System;
using System.Text.Json;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// Vehicles in scene files: <c>"vehicle": { "file": "Extensions/Vehicles/SmallCar.slvehicle", "locked": true, "lamps": true }</c>,
/// parked where its entity is placed, its lamps on when it says so; <c>"route": "&lt;id&gt;", "routeSpeed": 6</c>
/// has it drive along that entity's rail; <c>"trailer": "&lt;id&gt;"</c> hangs the trailer that stands behind it on its hitch; <c>"condition": [1, 1, 0.5, 1]</c> is how sound its front, rear, left and right are. It is its own look and body, so its entity takes no <c>solid</c>, <c>rigidBody</c> or <c>meshLook</c>. Read
/// before joints, so one finds its body.
/// </summary>
public sealed class VehicleKind : ComponentKind
{
    public const string Key = "vehicle";

    private const int Sides = 4;

    // In metres a second, for a route that says nothing: 22 km/h.
    private const float RouteSpeed = 6;

    private readonly VehicleTable _vehicles;
    private readonly VehicleLibrary _library;
    private readonly EntityNames _names;

    internal VehicleKind(VehicleTable vehicles, VehicleLibrary library, EntityNames names)
        : base(Key, 11)
    {
        BelongsToWorld = true;
        Exclude("solid");
        Exclude("rigidBody");
        Exclude("meshLook");
        SetFiles("file", new string[] { VehicleFile.Extension });
        SetRange("condition", 0, 1);
        SetEntity("route");
        SetRange("routeSpeed", 0.5, 60);
        SetEntity("trailer");
        SetDefaults("{ \"file\": \"\", \"locked\": false, \"lamps\": false }");
        SetStart("{ \"file\": \"" + VehiclesExtension.SmallCar + "\" }");
        _vehicles = vehicles;
        _library = library;
        _names = names;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        Span<float> sides = stackalloc float[Sides];
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            string path = fields.Text("file"u8, string.Empty);
            bool locked = fields.Switch("locked"u8, false);
            bool lamps = fields.Switch("lamps"u8, false);
            if (!fields.Numbers("condition"u8, sides))
            {
                sides.Fill(1);
            }

            bool missing;
            Entity route = fields.Reference("route"u8, out missing);
            float routeSpeed = fields.Number("routeSpeed"u8, RouteSpeed, 0.5f, 60);
            VehicleFile? file = null;
            if (path.Length > 0)
            {
                file = _library.Find(path);
            }

            if (file is null)
            {
                fields.Tell("file"u8, "names no vehicle that can be read.");
                continue;
            }

            try
            {
                _vehicles.Add(entities[i], file);
                _vehicles.SetLocked(entities[i], locked);
                _vehicles.Lamps.SetOn(entities[i], lamps);
                for (int side = 0; side < Sides; side++)
                {
                    _vehicles.Wear.SetCondition(entities[i], (VehicleSideType)(side + 1), sides[side]);
                }

                if (!route.IsNone)
                {
                    _vehicles.SetRoute(entities[i], route, routeSpeed);
                }

                _vehicles.Get(entities[i]).IsUsed = false;
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }

        HangTrailers(entities, data, context);
    }

    // Once all of them stand, as a trailer may come after what tows it.
    private void HangTrailers(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            bool missing;
            Entity trailer = fields.Reference("trailer"u8, out missing);
            if (trailer.IsNone || !_vehicles.Has(entities[i]))
            {
                continue;
            }

            if (!_vehicles.Has(trailer) || !_vehicles.Towing.Hitch(trailer, entities[i]))
            {
                fields.Tell("trailer"u8, "is no trailer whose drawbar is within 1.5 m of its hitch, so it tows nothing.");
                continue;
            }

            _vehicles.Get(entities[i]).IsUsed = false;
            _vehicles.Get(trailer).IsUsed = false;
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("file", _vehicles.GetFile(entity).Path);
        writer.WriteBoolean("locked", _vehicles.IsLocked(entity));
        if (_vehicles.Lamps.IsOn(entity))
        {
            writer.WriteBoolean("lamps", true);
        }

        if (_vehicles.Wear.GetCondition(entity, VehicleSideType.None) < 1)
        {
            writer.WriteStartArray("condition");
            for (int side = 0; side < Sides; side++)
            {
                writer.WriteNumberValue(_vehicles.Wear.GetCondition(entity, (VehicleSideType)(side + 1)));
            }

            writer.WriteEndArray();
        }

        Vehicle row = _vehicles.Get(entity);
        if (!row.Route.IsNone)
        {
            writer.WriteString("route", _names.GetId(row.Route).ToString());
            writer.WriteNumber("routeSpeed", row.RouteSpeed);
        }

        if (!row.Trailer.IsNone)
        {
            writer.WriteString("trailer", _names.GetId(row.Trailer).ToString());
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _vehicles.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _vehicles.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _vehicles.RemoveDestroyed(destroyed);
    }
}
