using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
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
        _solids = solids;
        _resources = resources;
        SetChoices("body", BodyNames);
        SetFiles("file", new string[] { SolidLoader.Extension });
        SetFiles("material", new string[] { ".slmat" });
        SetStart("{ \"box\": [1, 1, 1] }");
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its solid is not an object.");
                continue;
            }

            SolidDescription description;
            string problem;
            if (!TryReadShape(row, out description, out problem))
            {
                context.Problem(i, problem);
                continue;
            }

            if (!TryReadBody(row, ref description))
            {
                context.Problem(i, "its solid's body is not static, kinematic, dynamic or none.");
                continue;
            }

            description.Material = ReadText(row, "material"u8);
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

    private bool TryReadShape(JsonElement row, out SolidDescription description, out string problem)
    {
        description = new SolidDescription();
        problem = string.Empty;
        JsonElement value;
        if (row.TryGetProperty("file"u8, out value))
        {
            string file = string.Empty;
            if (value.ValueKind == JsonValueKind.String)
            {
                file = value.GetString()!;
            }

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

        if (row.TryGetProperty("box"u8, out value))
        {
            Vector3 size;
            if (!SolidJson.TryReadPoint(value, out size) || size.X <= 0 || size.Y <= 0 || size.Z <= 0)
            {
                problem = "its solid's box is not three sizes above zero.";
                return false;
            }

            description = SolidDescription.OfBox(size);
            return true;
        }

        Solid? solid;
        string found;
        if (!SolidJson.TryRead(row, out solid, out found))
        {
            problem = "its solid can't be read: " + found;
            return false;
        }

        description = SolidDescription.Of(solid!);
        return true;
    }

    // The body word, then the mass and whether paths go round it; false for a word that is none of the bodies.
    private static bool TryReadBody(JsonElement row, ref SolidDescription description)
    {
        JsonElement value;
        if (row.TryGetProperty("body"u8, out value))
        {
            int found = -1;
            for (int i = 0; i < BodyNames.Length; i++)
            {
                if (value.ValueKind == JsonValueKind.String && value.ValueEquals(BodyNames[i]))
                {
                    found = i;
                }
            }

            if (found < 0)
            {
                return false;
            }

            description.Body = (SolidBodyType)found;
        }

        description.IsObstacle = description.Body == SolidBodyType.Static;
        if (row.TryGetProperty("obstacle"u8, out value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False))
        {
            description.IsObstacle = value.GetBoolean();
        }

        if (row.TryGetProperty("mass"u8, out value) && value.ValueKind == JsonValueKind.Number)
        {
            description.Mass = value.GetSingle();
        }

        return true;
    }

    private static string ReadText(JsonElement row, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return string.Empty;
    }
}
