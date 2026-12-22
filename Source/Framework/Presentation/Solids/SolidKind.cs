using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>
/// Solids in scene files, the shape in one of three ways: <c>"solid": { "box": [2.2, 0.9, 0.95] }</c> (a box of that size standing
/// on its origin), <c>"solid": { "points": [[0, 0, 0], ...], "faces": [[0, 1, 2, 3], ...] }</c> or <c>"solid": { "file":
/// "Solids/Couch.slsolid" }</c>; then <c>"material": "Materials/Plaster.slmat"</c>, <c>"body": "static"</c> (or <c>kinematic</c>,
/// <c>dynamic</c>, <c>none</c>), a dynamic body's <c>"mass"</c> and <c>"obstacle"</c> (whether paths go round it: yes for a static
/// body, no for the rest), all but the shape left out at will. Read before bodies and joints, so a joint finds a solid's body.
/// </summary>
internal sealed class SolidKind : ComponentKind
{
    public const string Key = "solid";

    private static readonly string[] BodyNames = new string[] { "static", "kinematic", "dynamic", "none" };

    private readonly SolidTable _solids;
    private readonly ResourceManager _resources;

    public SolidKind(SolidTable solids, ResourceManager resources)
        : base(Key, 9)
    {
        Exclude("meshLook");
        Exclude("rigidBody");
        _solids = solids;
        _resources = resources;
        SetChoices("body", BodyNames);
        SetFiles("file", new string[] { SolidLoader.Extension });
        SetFiles("material", new string[] { ".slmat" });
        SetRange("mass", 0, 1000000);
        SetStart("{ \"box\": [1, 1, 1] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);
            SolidDescription description;
            string problem;
            if (!TryReadShape(fields, out description, out problem))
            {
                context.Problem(i, problem);
                continue;
            }

            description.Body = (SolidBodyType)fields.Word("body"u8, BodyNames, (int)SolidBodyType.Static);
            description.IsObstacle = fields.Switch("obstacle"u8, description.Body == SolidBodyType.Static);
            description.Mass = fields.Number("mass"u8, description.Mass);
            description.Material = fields.Text("material"u8, string.Empty);
            if (context.IsApart)
            {
                description.Body = SolidBodyType.None;
            }

            try
            {
                _solids.Add(entities[i], in description);
            }
            catch (InvalidOperationException exception)
            {
                context.Problem(i, exception.Message);
            }
            catch (ArgumentException exception)
            {
                context.Problem(i, exception.Message);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        SolidDescription description = _solids.GetDescription(entity);
        writer.WriteStartObject();
        if (description.File.Length > 0)
        {
            writer.WriteString("file", description.File);
        }
        else if (description.Box != Vector3.Zero)
        {
            writer.WriteStartArray("box");
            writer.WriteNumberValue(description.Box.X);
            writer.WriteNumberValue(description.Box.Y);
            writer.WriteNumberValue(description.Box.Z);
            writer.WriteEndArray();
        }
        else
        {
            SolidJson.Write(writer, description.Shape);
        }

        if (description.Material.Length > 0)
        {
            writer.WriteString("material", description.Material);
        }

        if (description.Body != SolidBodyType.Static)
        {
            writer.WriteString("body", BodyNames[(int)description.Body]);
        }

        if (description.Body == SolidBodyType.Dynamic && description.Mass > 0)
        {
            writer.WriteNumber("mass", description.Mass);
        }

        bool usual = description.Body == SolidBodyType.Static;
        if (description.Body != SolidBodyType.None && description.IsObstacle != usual)
        {
            writer.WriteBoolean("obstacle", description.IsObstacle);
        }

        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _solids.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _solids.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _solids.RemoveDestroyed(destroyed);
    }

    private bool TryReadShape(FieldReader fields, out SolidDescription description, out string problem)
    {
        description = new SolidDescription();
        problem = string.Empty;
        JsonElement value;
        if (fields.TryGet("file"u8, out value))
        {
            string file = fields.Text("file"u8, string.Empty);
            Solid? read;
            string? reason;
            if (file.Length == 0 || !_resources.TryLoad<Solid>(file, out read, out reason))
            {
                problem = "its solid's file " + file + " can't be read.";
                return false;
            }

            description = SolidDescription.Of(read!);
            description.File = file;
            return true;
        }

        if (fields.TryGet("box"u8, out value))
        {
            Vector3 size = fields.Vector("box"u8, Vector3.Zero);
            if (size.X <= 0 || size.Y <= 0 || size.Z <= 0)
            {
                problem = "its solid's box is not three sizes above zero.";
                return false;
            }

            description = SolidDescription.OfBox(size);
            return true;
        }

        Solid? solid;
        string found;
        if (!SolidJson.TryRead(fields.Data, out solid, out found))
        {
            problem = "its solid can't be read: " + found;
            return false;
        }

        description = SolidDescription.Of(solid!);
        return true;
    }
}
