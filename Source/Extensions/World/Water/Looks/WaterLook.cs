using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Water.Looks;

/// <summary>
/// A kind of water, read from a <c>.slwater</c> file that every body naming it shares: <c>{ "waves": { "wavelength": 6, "height": 0.25,
/// "steepness": 0.5, "spread": 50, "calm": 0.25, "fullWind": 10, "dampDepth": 2, "speed": 1, "seed": 1 }, "river": { "ripple": 0.04,
/// "rippleLength": 1 }, "color": { "absorption", "scatter", "murk", "peak" }, "surface": { "gloss", "reflection", "refraction",
/// "detailScale", "detailStrength", "normalMap", "paint" }, "foam": { "color", "crest", "shore", "flow", "scale", "life", "map" },
/// "caustics": { "strength", "depth" }, "shore": { "wetHeight" }, "under": { "shafts" }, "mist": { "density", "height" }, "sounds":
/// { "loop", "splash", "wade", "under" } }</c>, each left out at its default. Pattern: Flyweight.
/// </summary>
public sealed class WaterLook
{
    public const string Extension = ".slwater";

    /// <summary>The longest median wavelength and the highest waves a look takes, in metres.</summary>
    public const float MostWavelength = 80;
    public const float MostHeight = 4;

    public readonly string Path;

    /// <summary>The median length of the waves, in metres: the eight lie between half and double it.</summary>
    public float Wavelength;

    /// <summary>The usual height from trough to crest at full wind, in metres.</summary>
    public float Height;

    /// <summary>0 are round sines, 1 the sharpest crests that make no loops.</summary>
    public float Steepness;

    /// <summary>How many degrees the waves fan round the body's heading.</summary>
    public float Spread;

    /// <summary>The share of the height left without wind.</summary>
    public float Calm;

    /// <summary>The wind at which the waves stand whole, in metres a second.</summary>
    public float FullWind;

    /// <summary>The scale of the waves' speed; 1 is what waves on deep water do.</summary>
    public float Speed;

    /// <summary>Which eight waves.</summary>
    public int Seed;

    /// <summary>The scale of the lengths of a river's ripples.</summary>
    public float RippleLength;

    /// <summary>A painted mask of the small ripples' tilts and one of the foam, which repeat; empty takes the Engine's own.</summary>
    public string NormalMap;
    public string FoamMap;

    /// <summary>The mist over a lake or the sea: how thick, and how high in metres.</summary>
    public float MistDensity;
    public float MistHeight;

    public string LoopSound;
    public string SplashSound;
    public string WadeSound;
    public string UnderSound;

    /// <summary>What the shaders read of it.</summary>
    public WaterLookValues Values;

    private WaterLook(string path)
    {
        Path = path;
        NormalMap = string.Empty;
        FoamMap = string.Empty;
        LoopSound = string.Empty;
        SplashSound = string.Empty;
        WadeSound = string.Empty;
        UnderSound = string.Empty;
    }

    /// <summary>The look of a file's object; what is wrong in it is added to the problems, and its default or the nearest number that can be used.</summary>
    public static WaterLook Read(JsonElement root, string path, List<string> problems)
    {
        WaterLook look = new WaterLook(path);
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        look.ReadWaves(fields);
        look.ReadSurface(fields);
        look.ReadFoam(fields);
        FieldReader mist = fields.Inside("mist"u8);
        look.MistDensity = mist.Number("density"u8, 0, 0, 1);
        look.MistHeight = mist.Number("height"u8, 2, 0.5f, 10);
        FieldReader sounds = fields.Inside("sounds"u8);
        look.LoopSound = sounds.Text("loop"u8, string.Empty);
        look.SplashSound = sounds.Text("splash"u8, string.Empty);
        look.WadeSound = sounds.Text("wade"u8, string.Empty);
        look.UnderSound = sounds.Text("under"u8, string.Empty);
        fields.TellUnread();
        return look;
    }

    /// <summary>The look of an empty file, every field at its default.</summary>
    public static WaterLook MakeDefault(string path)
    {
        List<string> problems = new List<string>();
        return Read(default, path, problems);
    }

    private void ReadWaves(FieldReader fields)
    {
        FieldReader waves = fields.Inside("waves"u8);
        Wavelength = waves.Number("wavelength"u8, 6, 0.2f, MostWavelength);
        Height = waves.Number("height"u8, 0.25f, 0, MostHeight);
        Steepness = waves.Number("steepness"u8, 0.5f, 0, 1);
        Spread = waves.Number("spread"u8, 50, 0, 180);
        Calm = waves.Number("calm"u8, 0.25f, 0, 1);
        FullWind = waves.Number("fullWind"u8, 10, 1, 30);
        Values.DampDepth = waves.Number("dampDepth"u8, 2, 0.1f, 20);
        Speed = waves.Number("speed"u8, 1, 0.2f, 2);
        Seed = waves.Int("seed"u8, 1, 0, 65535);
        FieldReader river = fields.Inside("river"u8);
        Values.Ripple = river.Number("ripple"u8, 0.04f, 0, 0.3f);
        RippleLength = river.Number("rippleLength"u8, 1, 0.2f, 5);
    }

    private void ReadSurface(FieldReader fields)
    {
        FieldReader color = fields.Inside("color"u8);
        Vector3 absorption = new Vector3(0.45f, 0.09f, 0.06f);
        Values.Absorption = ReadColor(color, "absorption"u8, absorption, 10);
        Vector3 scatter = new Vector3(0.02f, 0.09f, 0.10f);
        Values.Scatter = ReadColor(color, "scatter"u8, scatter, 1);
        Values.Murk = color.Number("murk"u8, 0.25f, 0, 10);
        Values.Peak = color.Number("peak"u8, 0.6f, 0, 2);
        FieldReader surface = fields.Inside("surface"u8);
        Values.Gloss = surface.Number("gloss"u8, 0.85f, 0, 1);
        Values.Reflection = surface.Number("reflection"u8, 1, 0, 2);
        Values.Refraction = surface.Number("refraction"u8, 0.08f, 0, 0.5f);
        Values.DetailScale = surface.Number("detailScale"u8, 1.5f, 0.25f, 8);
        Values.DetailStrength = surface.Number("detailStrength"u8, 0.35f, 0, 1);
        NormalMap = surface.Text("normalMap"u8, string.Empty);
        Values.Paint = surface.Number("paint"u8, 0.6f, 0.2f, 1);
        FieldReader caustics = fields.Inside("caustics"u8);
        Values.Caustics = caustics.Number("strength"u8, 1, 0, 3);
        Values.CausticDepth = caustics.Number("depth"u8, 4, 0.2f, 20);
        FieldReader shore = fields.Inside("shore"u8);
        Values.WetHeight = shore.Number("wetHeight"u8, 0.3f, 0, 2);
        FieldReader under = fields.Inside("under"u8);
        Values.Shafts = under.Number("shafts"u8, 1, 0, 2);
    }

    private void ReadFoam(FieldReader fields)
    {
        FieldReader foam = fields.Inside("foam"u8);
        Vector3 color = new Vector3(0.9f, 0.92f, 0.9f);
        Values.FoamColor = ReadColor(foam, "color"u8, color, 1);
        Values.FoamCrest = foam.Number("crest"u8, 0.6f, 0, 2);
        Values.FoamShore = foam.Number("shore"u8, 0.25f, 0, 2);
        Values.FoamFlow = foam.Number("flow"u8, 1, 0, 2);
        Values.FoamScale = foam.Number("scale"u8, 2, 0.25f, 16);
        Values.FoamLife = foam.Number("life"u8, 5, 0.5f, 20);
        FoamMap = foam.Text("map"u8, string.Empty);
    }

    // Three numbers from 0 to the most, each outside told and held.
    private static Vector3 ReadColor(FieldReader fields, ReadOnlySpan<byte> name, Vector3 fallback, float most)
    {
        Vector3 read = fields.Vector(name, fallback);
        Vector3 top = new Vector3(most);
        Vector3 held = Vector3.Clamp(read, Vector3.Zero, top);
        if (held != read)
        {
            fields.Tell(name, "has a number outside what it takes, so the nearest it takes is used.");
        }

        return held;
    }
}
