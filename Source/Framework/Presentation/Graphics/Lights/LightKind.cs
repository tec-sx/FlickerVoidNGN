using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Presentation.Graphics.Lights;

/// <summary>
/// Lights in scene files, one kind each: <c>"pointLight": { "color": [1, 0.8, 0.6], "intensity": 4, "range": 6, "sourceRadius": 0.05,
/// "castsShadows": true, "on": true, "layer": 0 }</c>, and <c>"spotLight"</c> with <c>innerAngle</c> and <c>outerAngle</c> in degrees
/// and a <c>cookie</c> texture; everything may be left out for the Engine's defaults. Saves keep which lights were turned on or off
/// or given another colour since they were read.
/// </summary>
internal sealed class LightKind : ComponentKind
{
    public const string PointKey = "pointLight";
    public const string SpotKey = "spotLight";

    private readonly RenderManager _graphics;
    private readonly ResourceManager _resources;
    private readonly bool _spot;

    public LightKind(RenderManager graphics, ResourceManager resources, bool spot)
        : base(NameOf(spot), OrderOf(spot))
    {
        _graphics = graphics;
        _resources = resources;
        _spot = spot;
        SetMinimum("color", 0);
        SetMinimum("intensity", 0);
        SetRange("range", 0.05, 10000);
        SetRange("sourceRadius", 0, 100);
        if (spot)
        {
            SetRange("innerAngle", 0, 88);
            SetRange("outerAngle", 1, 89);
            Exclude(PointKey);
        }
        else
        {
            Exclude(SpotKey);
        }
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
        LightTable lights = _graphics.Lights;
        for (int i = 0; i < entities.Length; i++)
        {
            FieldReader fields = FieldReader.ForRow(data[i], this, context, i);

            int layer;
            if (!GraphicsScenes.TryReadLayer(fields, context, i, out layer))
            {
                continue;
            }

            Entity entity = entities[i];
            if (_spot)
            {
                string cookie;
                SpotLight light = ReadSpot(fields, context, i, out cookie);
                lights.AddSpot(entity, in light);
                lights.SetCookiePath(entity, cookie);
            }
            else
            {
                PointLight light = ReadPoint(fields);
                lights.AddPoint(entity, in light);
            }

            if (!fields.Switch("on"u8, true))
            {
                lights.SetOn(entity, false);
            }

            lights.SetLayer(entity, layer);
            lights.ClearChanged(entity);
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        LightTable lights = _graphics.Lights;
        writer.WriteStartObject();
        if (_spot)
        {
            SpotLight light = lights.GetSpot(entity);
            GraphicsScenes.WriteVector(writer, "color", light.Color);
            writer.WriteNumber("intensity", light.Intensity);
            writer.WriteNumber("range", light.Range);
            writer.WriteNumber("innerAngle", light.InnerConeAngle);
            writer.WriteNumber("outerAngle", light.OuterConeAngle);
            writer.WriteNumber("sourceRadius", light.SourceRadius);
            WriteShadows(writer, light.CastsShadows);
            string cookie = lights.GetCookiePath(entity);
            if (cookie.Length > 0)
            {
                writer.WriteString("cookie", cookie);
            }
        }
        else
        {
            PointLight light = lights.GetPoint(entity);
            GraphicsScenes.WriteVector(writer, "color", light.Color);
            writer.WriteNumber("intensity", light.Intensity);
            writer.WriteNumber("range", light.Range);
            writer.WriteNumber("sourceRadius", light.SourceRadius);
            WriteShadows(writer, light.CastsShadows);
        }

        if (!lights.IsOn(entity))
        {
            writer.WriteBoolean("on", false);
        }

        GraphicsScenes.WriteLayer(writer, lights.GetLayer(entity));
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        LightTable lights = _graphics.Lights;
        return lights.Has(entity) && lights.IsSpot(entity) == _spot;
    }

    public override void Remove(Entity entity)
    {
        if (Has(entity))
        {
            _graphics.Lights.Remove(entity);
        }
    }

    // The Render Manager forgets destroyed entities in all its tables at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        LightTable lights = _graphics.Lights;
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!Has(entity) || !lights.WasChanged(entity))
            {
                continue;
            }

            Vector3 color;
            float intensity;
            if (_spot)
            {
                SpotLight light = lights.GetSpot(entity);
                color = light.Color;
                intensity = light.Intensity;
            }
            else
            {
                PointLight light = lights.GetPoint(entity);
                color = light.Color;
                intensity = light.Intensity;
            }

            writer.Write(names.GetId(entity));
            writer.Write(lights.IsOn(entity));
            writer.Write(color.X);
            writer.Write(color.Y);
            writer.Write(color.Z);
            writer.Write(intensity);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        LightTable lights = _graphics.Lights;
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            bool on = reader.ReadBool();
            float red = reader.ReadNumber();
            float green = reader.ReadNumber();
            float blue = reader.ReadNumber();
            float intensity = reader.ReadNumber();
            Entity entity = names.Find(id);
            if (entity.IsNone || !Has(entity))
            {
                continue;
            }

            lights.SetColor(entity, new Vector3(red, green, blue), intensity);
            lights.SetOn(entity, on);
        }
    }

    private static string NameOf(bool spot)
    {
        if (spot)
        {
            return SpotKey;
        }

        return PointKey;
    }

    private static int OrderOf(bool spot)
    {
        if (spot)
        {
            return 42;
        }

        return 41;
    }

    private static PointLight ReadPoint(FieldReader fields)
    {
        PointLight light = PointLight.Default();
        light.Color = fields.Vector("color"u8, light.Color);
        light.Intensity = fields.Number("intensity"u8, light.Intensity);
        light.Range = fields.Number("range"u8, light.Range);
        light.SourceRadius = fields.Number("sourceRadius"u8, light.SourceRadius);
        light.CastsShadows = fields.Switch("castsShadows"u8, light.CastsShadows);
        return light;
    }

    private SpotLight ReadSpot(FieldReader fields, SceneContext context, int index, out string cookie)
    {
        SpotLight light = SpotLight.Default();
        light.Color = fields.Vector("color"u8, light.Color);
        light.Intensity = fields.Number("intensity"u8, light.Intensity);
        light.Range = fields.Number("range"u8, light.Range);
        light.InnerConeAngle = fields.Number("innerAngle"u8, light.InnerConeAngle);
        light.OuterConeAngle = fields.Number("outerAngle"u8, light.OuterConeAngle);
        if (light.InnerConeAngle > light.OuterConeAngle)
        {
            fields.Tell("innerAngle"u8, "is wider than its outerAngle, so it is as wide.");
            light.InnerConeAngle = light.OuterConeAngle;
        }

        light.SourceRadius = fields.Number("sourceRadius"u8, light.SourceRadius);
        light.CastsShadows = fields.Switch("castsShadows"u8, light.CastsShadows);
        cookie = fields.Text("cookie"u8, "");
        if (cookie.Length > 0)
        {
            Texture? texture;
            string? problem;
            if (_resources.TryLoad<Texture>(cookie, out texture, out problem))
            {
                light.Cookie = texture!.Handle;
            }
            else
            {
                context.Problem(index, "its spot light's cookie " + cookie + " can't be read: " + problem);
                cookie = "";
            }
        }

        return light;
    }

    private static void WriteShadows(Utf8JsonWriter writer, bool castsShadows)
    {
        if (castsShadows)
        {
            writer.WriteBoolean("castsShadows", true);
        }
    }
}
