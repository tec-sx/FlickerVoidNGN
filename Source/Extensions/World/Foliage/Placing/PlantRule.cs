using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>Where one plant of a scatter grows, and how close: every band passes 1 inside it and falls to 0 over its soft edge.</summary>
internal struct PlantRule
{
    private const float SoftSlope = 5;
    private const float SoftAltitude = 1;

    public string Plant;

    /// <summary>Metres between neighbours at a density of 1; 0 for twice the plant's radius.</summary>
    public float Spacing;

    /// <summary>The share of the places that carry a plant.</summary>
    public float Density;

    /// <summary>The least and most slope of the ground, in degrees, and world height, in metres.</summary>
    public Vector2 Slope;
    public Vector2 Altitude;

    /// <summary>A layer of the terrain, empty for any, and the weight it must have.</summary>
    public string Layer;
    public float LayerLeast;

    /// <summary>How large the patches are it grows in, in metres, and how far it thins between them.</summary>
    public Vector2 Noise;

    /// <summary>Metres round it in which the rules after it place nothing.</summary>
    public float KeepsClear;
    public Vector2 Scale;

    public static PlantRule Read(FieldReader fields)
    {
        PlantRule rule = new PlantRule();
        rule.Plant = fields.Text("plant"u8, string.Empty);
        rule.Spacing = fields.Number("spacing"u8, 0, 0, 50);
        rule.Density = fields.Number("density"u8, 1, 0, 1);
        rule.Slope = PlantFileReader.ReadRange(fields, "slope"u8, new Vector2(0, 45), 0, 90);
        rule.Altitude = PlantFileReader.ReadRange(fields, "altitude"u8, new Vector2(-10000, 10000), -10000, 10000);
        rule.Layer = fields.Text("layer"u8, string.Empty);
        rule.LayerLeast = fields.Number("layerLeast"u8, 0.5f, 0, 1);
        Span<float> noise = stackalloc float[2];
        noise.Clear();
        fields.Numbers("noise"u8, noise);
        rule.Noise = new Vector2(Math.Clamp(noise[0], 0, 500), Math.Clamp(noise[1], 0, 1));
        rule.KeepsClear = fields.Number("keepsClear"u8, 0, 0, 20);
        rule.Scale = PlantFileReader.ReadRange(fields, "scale"u8, new Vector2(0, 0), 0, 4);
        fields.TellUnread();
        return rule;
    }

    public readonly void Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("plant", Plant);
        WriteNumber(writer, "spacing", Spacing, 0);
        WriteNumber(writer, "density", Density, 1);
        WritePair(writer, "slope", Slope, new Vector2(0, 45));
        WritePair(writer, "altitude", Altitude, new Vector2(-10000, 10000));
        if (Layer.Length > 0)
        {
            writer.WriteString("layer", Layer);
            writer.WriteNumber("layerLeast", LayerLeast);
        }

        WritePair(writer, "noise", Noise, Vector2.Zero);
        WriteNumber(writer, "keepsClear", KeepsClear, 0);
        WritePair(writer, "scale", Scale, Vector2.Zero);
        writer.WriteEndObject();
    }

    /// <summary>What the ground's slope and height leave of the density, from 0 to 1.</summary>
    public readonly float PassGround(float height, Vector3 normal)
    {
        float slope = float.RadiansToDegrees(MathF.Acos(Math.Clamp(normal.Y, -1, 1)));
        return Band(slope, Slope, SoftSlope) * Band(height, Altitude, SoftAltitude);
    }

    /// <summary>What the patches leave of the density at a place, from 0 to 1.</summary>
    public readonly float PassNoise(float x, float z, uint salt)
    {
        if (Noise.X <= 0 || Noise.Y <= 0)
        {
            return 1;
        }

        float noise = ScatterLattice.Noise(x / Noise.X, z / Noise.X, salt);
        float share = Math.Clamp((noise - 0.35f) / 0.3f, 0, 1);
        return float.Lerp(1, share * share * (3 - 2 * share), Noise.Y);
    }

    private static float Band(float value, Vector2 band, float soft)
    {
        float above = Math.Clamp((value - band.X) / soft + 1, 0, 1);
        float below = Math.Clamp((band.Y - value) / soft + 1, 0, 1);
        return above * below;
    }

    private static void WriteNumber(Utf8JsonWriter writer, string name, float value, float usual)
    {
        if (value != usual)
        {
            writer.WriteNumber(name, value);
        }
    }

    private static void WritePair(Utf8JsonWriter writer, string name, Vector2 value, Vector2 usual)
    {
        if (value == usual)
        {
            return;
        }

        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
