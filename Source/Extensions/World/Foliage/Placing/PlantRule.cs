using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Plants;
using Straylight.Framework.Reading;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>Where one plant of a scatter or of a palette grows, and how close: every band passes 1 inside it and falls to 0 over its soft edge.</summary>
public struct PlantRule
{
    /// <summary>The most metres from the water a rule asks about: it then grows at any distance.</summary>
    public const float MostShore = 1000;

    private const float SoftSlope = 5;
    private const float SoftAltitude = 1;
    private const float SoftShore = 0.5f;
    private const float SoftDepth = 0.12f;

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

    /// <summary>The least and most metres from the water's edge on land, and the least and most depth of the water it stands in: none and dry ground at first.</summary>
    public Vector2 Shore;
    public Vector2 Depth;

    /// <summary>How large the patches are it grows in, in metres, and how far it thins between them.</summary>
    public Vector2 Noise;

    /// <summary>Metres round it in which the rules after it place nothing.</summary>
    public float KeepsClear;
    public Vector2 Scale;

    /// <summary>A rule for a plant by which it grows anywhere dry that is not too steep.</summary>
    public static PlantRule Of(string plant)
    {
        PlantRule rule = new PlantRule();
        rule.Plant = plant;
        rule.Density = 1;
        rule.Slope = new Vector2(0, 45);
        rule.Altitude = new Vector2(-10000, 10000);
        rule.Layer = string.Empty;
        rule.LayerLeast = 0.5f;
        rule.Shore = new Vector2(0, MostShore);
        return rule;
    }

    internal static PlantRule[] ReadList(FieldReader fields, ReadOnlySpan<byte> name, int most, SceneContext context, int row)
    {
        List<PlantRule> rules = new List<PlantRule>();
        JsonElement list;
        if (!fields.TryGetList(name, out list))
        {
            return Array.Empty<PlantRule>();
        }

        foreach (JsonElement element in list.EnumerateArray())
        {
            string where = "plant " + rules.Count.ToString(CultureInfo.InvariantCulture);
            FieldReader entry = fields.Over(element, where);
            PlantRule rule = Read(entry);
            if (rules.Count == most)
            {
                context.Problem(row, "it names more than " + most.ToString(CultureInfo.InvariantCulture) + " plants, so the rest are left out.");
                break;
            }

            if (rule.Plant.Length == 0)
            {
                context.Problem(row, "one of its plants is not named, so nothing grows of it.");
            }

            rules.Add(rule);
        }

        return rules.ToArray();
    }

    internal static void WriteList(Utf8JsonWriter writer, string name, PlantRule[] rules)
    {
        writer.WriteStartArray(name);
        for (int i = 0; i < rules.Length; i++)
        {
            rules[i].Write(writer);
        }

        writer.WriteEndArray();
    }

    internal static PlantRule Read(FieldReader fields)
    {
        PlantRule rule = new PlantRule();
        rule.Plant = fields.Text("plant"u8, string.Empty);
        rule.Spacing = fields.Number("spacing"u8, 0, 0, 50);
        rule.Density = fields.Number("density"u8, 1, 0, 1);
        rule.Slope = PlantFileReader.ReadRange(fields, "slope"u8, new Vector2(0, 45), 0, 90);
        rule.Altitude = PlantFileReader.ReadRange(fields, "altitude"u8, new Vector2(-10000, 10000), -10000, 10000);
        rule.Layer = fields.Text("layer"u8, string.Empty);
        rule.LayerLeast = fields.Number("layerLeast"u8, 0.5f, 0, 1);
        rule.Shore = PlantFileReader.ReadRange(fields, "shore"u8, new Vector2(0, MostShore), 0, MostShore);
        rule.Depth = PlantFileReader.ReadRange(fields, "depth"u8, Vector2.Zero, 0, 10);
        Span<float> noise = stackalloc float[2];
        noise.Clear();
        fields.Numbers("noise"u8, noise);
        rule.Noise = new Vector2(Math.Clamp(noise[0], 0, 500), Math.Clamp(noise[1], 0, 1));
        rule.KeepsClear = fields.Number("keepsClear"u8, 0, 0, 20);
        rule.Scale = PlantFileReader.ReadRange(fields, "scale"u8, new Vector2(0, 0), 0, 4);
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

        WritePair(writer, "shore", Shore, new Vector2(0, MostShore));
        WritePair(writer, "depth", Depth, Vector2.Zero);
        WritePair(writer, "noise", Noise, Vector2.Zero);
        WriteNumber(writer, "keepsClear", KeepsClear, 0);
        WritePair(writer, "scale", Scale, Vector2.Zero);
        writer.WriteEndObject();
    }

    /// <summary>Metres between neighbours of the plant at a density of 1.</summary>
    internal readonly float FindSpacing(Plant plant)
    {
        float spacing = Spacing;
        if (spacing <= 0)
        {
            spacing = plant.Radius * 2;
        }

        return MathF.Max(spacing, 0.1f);
    }

    /// <summary>The least and most scale of the plant's copies.</summary>
    internal readonly Vector2 FindScale(Plant plant)
    {
        if (Scale.Y > 0)
        {
            return Scale;
        }

        return new Vector2(plant.File.ScaleLeast, plant.File.ScaleMost);
    }

    /// <summary>What the ground's slope and height leave of the density, from 0 to 1.</summary>
    public readonly float PassGround(float height, Vector3 normal)
    {
        float slope = float.RadiansToDegrees(MathF.Acos(Math.Clamp(normal.Y, -1, 1)));
        return Band(slope, Slope, SoftSlope) * Band(height, Altitude, SoftAltitude);
    }

    /// <summary>Whether it matters to it how far the water is.</summary>
    public readonly bool AsksShore
    {
        get
        {
            return Shore.X > 0 || Shore.Y < MostShore;
        }
    }

    /// <summary>What the water leaves of the density, from 0 to 1, by its depth there, 0 on dry ground, and the metres from its edge, below 0 in it.</summary>
    public readonly float PassWater(float depth, float shore)
    {
        float pass = Band(depth, Depth, SoftDepth);
        if (AsksShore)
        {
            pass *= Band(MathF.Max(shore, 0), Shore, SoftShore);
        }

        return pass;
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
