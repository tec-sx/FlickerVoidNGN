using System;
using System.Text.Json;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Vehicles;

/// <summary>
/// Vehicles in scene files: <c>"vehicle": { "file": "Extensions/Vehicles/SmallCar.slvehicle", "locked": true }</c>, parked where its
/// entity is placed. It is its own look and body, so its entity takes no <c>solid</c>, <c>rigidBody</c> or <c>meshLook</c>. Read
/// before joints, so one finds its body.
/// </summary>
public sealed class VehicleKind : ComponentKind
{
    public const string Key = "vehicle";

    private readonly VehicleTable _vehicles;
    private readonly VehicleLibrary _library;

    internal VehicleKind(VehicleTable vehicles, VehicleLibrary library)
        : base(Key, 11)
    {
        BelongsToWorld = true;
        Exclude("solid");
        Exclude("rigidBody");
        Exclude("meshLook");
        SetFiles("file", new string[] { VehicleFile.Extension });
        SetDefaults("{ \"file\": \"\", \"locked\": false }");
        SetStart("{ \"file\": \"" + VehiclesExtension.SmallCar + "\" }");
        _vehicles = vehicles;
        _library = library;
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            string path = fields.Text("file"u8, string.Empty);
            bool locked = fields.Switch("locked"u8, false);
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
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("file", _vehicles.GetFile(entity).Path);
        writer.WriteBoolean("locked", _vehicles.IsLocked(entity));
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
