using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// The values of the Engine's lighting mood by the names files give them (the field's name, starting small: <c>sunColor</c>), each
/// with its kind and its owner, and laid out as one row of 114 numbers (a colour or a direction three of them) with five choices
/// beside, so moods blend as rows of numbers and are written into the Engine's <see cref="LightingMood"/> once a frame. The table
/// is the one place that lists them; its order is the mood's. Pattern: Table.
/// </summary>
public static class MoodValues
{
    /// <summary>How many values a mood has.</summary>
    public const int Count = 85;

    /// <summary>How many numbers a row of them takes.</summary>
    public const int FloatCount = 114;

    public const int SunDirection = 0;
    public const int Ambient = 1;
    public const int SunShadowDistance = 2;
    public const int SunAngle = 3;
    public const int SunColor = 4;
    public const int SunIntensity = 5;
    public const int MoonDirection = 6;
    public const int MoonColor = 7;
    public const int MoonIntensity = 8;
    public const int SkyZenith = 9;
    public const int SkyHorizon = 10;
    public const int SkyGround = 11;
    public const int HorizonSoftness = 12;
    public const int SunDiscSize = 13;
    public const int SunDiscIntensity = 14;
    public const int SunGlow = 15;
    public const int SunGlowSize = 16;
    public const int MoonDiscSize = 17;
    public const int MoonDiscIntensity = 18;
    public const int MoonCorona = 19;
    public const int StarPole = 20;
    public const int StarIntensity = 21;
    public const int SkyMaskStrength = 22;
    public const int SkyBandColor = 23;
    public const int FogDensity = 24;
    public const int FogColor = 25;
    public const int FogAnisotropy = 26;
    public const int FogHeight = 27;
    public const int FogHeightFalloff = 28;
    public const int FogRange = 29;
    public const int FogNoise = 30;
    public const int FogNoiseScale = 31;
    public const int FogWind = 32;
    public const int FogWindSpeed = 33;
    public const int BeamIntensity = 34;
    public const int BeamHeight = 35;
    public const int BeamColor = 36;
    public const int Rain = 37;
    public const int Dust = 38;
    public const int HazeDensity = 39;
    public const int HazeStart = 40;
    public const int HazeMax = 41;
    public const int HazeHeight = 42;
    public const int HazeHeightFalloff = 43;
    public const int HazeColor = 44;
    public const int HazeFromSky = 45;
    public const int AmbientOcclusion = 46;
    public const int AmbientOcclusionRadius = 47;
    public const int Reflection = 48;
    public const int ReflectionIntensity = 49;
    public const int ContactShadowLength = 50;
    public const int ShadowDarkness = 51;
    public const int ShadowColor = 52;
    public const int Bloom = 53;
    public const int BloomRadius = 54;
    public const int Dirt = 55;
    public const int DirtAmount = 56;
    public const int VignetteIntensity = 57;
    public const int VignetteRadius = 58;
    public const int VignetteSoftness = 59;
    public const int VignetteRoundness = 60;
    public const int VignetteColor = 61;
    public const int Flare = 62;
    public const int FlareIntensity = 63;
    public const int FlareThreshold = 64;
    public const int FlareThresholdRange = 65;
    public const int Exposure = 66;
    public const int Contrast = 67;
    public const int Power = 68;
    public const int Saturation = 69;
    public const int Tint = 70;
    public const int Tonemapper = 71;
    public const int WhitePoint = 72;
    public const int Canvas = 73;
    public const int CanvasTiling = 74;
    public const int CanvasIntensity = 75;
    public const int CanvasTint = 76;
    public const int SkyFieldOfView = 77;
    public const int DepthNearStart = 78;
    public const int DepthNearEnd = 79;
    public const int DepthNearAmount = 80;
    public const int DepthNearBurn = 81;
    public const int DepthFarStart = 82;
    public const int DepthFarEnd = 83;
    public const int DepthFarAmount = 84;

    private static readonly string[] Names = new string[Count];
    private static readonly MoodValueKindType[] Kinds = new MoodValueKindType[Count];
    private static readonly MoodOwnerType[] Owners = new MoodOwnerType[Count];
    private static readonly int[] Offsets = new int[Count];
    private static readonly Dictionary<string, int> ByName = new Dictionary<string, int>(StringComparer.Ordinal);
    private static int _added;
    private static int _floats;

    static MoodValues()
    {
        Add("sunDirection", MoodValueKindType.Direction, MoodOwnerType.World);
        Add("ambient", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunShadowDistance", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunAngle", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("sunIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("moonDirection", MoodValueKindType.Direction, MoodOwnerType.World);
        Add("moonColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("moonIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("skyZenith", MoodValueKindType.Color, MoodOwnerType.World);
        Add("skyHorizon", MoodValueKindType.Color, MoodOwnerType.World);
        Add("skyGround", MoodValueKindType.Color, MoodOwnerType.World);
        Add("horizonSoftness", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunDiscSize", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunDiscIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunGlow", MoodValueKindType.Number, MoodOwnerType.World);
        Add("sunGlowSize", MoodValueKindType.Number, MoodOwnerType.World);
        Add("moonDiscSize", MoodValueKindType.Number, MoodOwnerType.World);
        Add("moonDiscIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("moonCorona", MoodValueKindType.Number, MoodOwnerType.World);
        Add("starPole", MoodValueKindType.Direction, MoodOwnerType.World);
        Add("starIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("skyMaskStrength", MoodValueKindType.Number, MoodOwnerType.World);
        Add("skyBandColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("fogDensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("fogAnisotropy", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogHeight", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogHeightFalloff", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogRange", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogNoise", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogNoiseScale", MoodValueKindType.Number, MoodOwnerType.World);
        Add("fogWind", MoodValueKindType.Direction, MoodOwnerType.World);
        Add("fogWindSpeed", MoodValueKindType.Number, MoodOwnerType.World);
        Add("beamIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("beamHeight", MoodValueKindType.Number, MoodOwnerType.World);
        Add("beamColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("rain", MoodValueKindType.Number, MoodOwnerType.World);
        Add("dust", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeDensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeStart", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeMax", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeHeight", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeHeightFalloff", MoodValueKindType.Number, MoodOwnerType.World);
        Add("hazeColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("hazeFromSky", MoodValueKindType.Number, MoodOwnerType.World);
        Add("ambientOcclusion", MoodValueKindType.Number, MoodOwnerType.World);
        Add("ambientOcclusionRadius", MoodValueKindType.Number, MoodOwnerType.World);
        Add("reflection", MoodValueKindType.Texture, MoodOwnerType.World);
        Add("reflectionIntensity", MoodValueKindType.Number, MoodOwnerType.World);
        Add("contactShadowLength", MoodValueKindType.Number, MoodOwnerType.World);
        Add("shadowDarkness", MoodValueKindType.Number, MoodOwnerType.World);
        Add("shadowColor", MoodValueKindType.Color, MoodOwnerType.World);
        Add("bloom", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("bloomRadius", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("dirt", MoodValueKindType.Texture, MoodOwnerType.Lens);
        Add("dirtAmount", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("vignetteIntensity", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("vignetteRadius", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("vignetteSoftness", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("vignetteRoundness", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("vignetteColor", MoodValueKindType.Color, MoodOwnerType.Lens);
        Add("flare", MoodValueKindType.Flare, MoodOwnerType.Lens);
        Add("flareIntensity", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("flareThreshold", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("flareThresholdRange", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("exposure", MoodValueKindType.Number, MoodOwnerType.World);
        Add("contrast", MoodValueKindType.Number, MoodOwnerType.World);
        Add("power", MoodValueKindType.Number, MoodOwnerType.World);
        Add("saturation", MoodValueKindType.Number, MoodOwnerType.World);
        Add("tint", MoodValueKindType.Color, MoodOwnerType.World);
        Add("tonemapper", MoodValueKindType.Tonemapper, MoodOwnerType.Lens);
        Add("whitePoint", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("canvas", MoodValueKindType.Texture, MoodOwnerType.Lens);
        Add("canvasTiling", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("canvasIntensity", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("canvasTint", MoodValueKindType.Color, MoodOwnerType.Lens);
        Add("skyFieldOfView", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthNearStart", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthNearEnd", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthNearAmount", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthNearBurn", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthFarStart", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthFarEnd", MoodValueKindType.Number, MoodOwnerType.Lens);
        Add("depthFarAmount", MoodValueKindType.Number, MoodOwnerType.Lens);
    }

    /// <summary>The value of the name; -1 for a name the mood does not have.</summary>
    public static int Find(string name)
    {
        int value;
        if (ByName.TryGetValue(name, out value))
        {
            return value;
        }

        return -1;
    }

    public static string GetName(int value)
    {
        return Names[value];
    }

    public static MoodValueKindType GetKind(int value)
    {
        return Kinds[value];
    }

    public static MoodOwnerType GetOwner(int value)
    {
        return Owners[value];
    }

    /// <summary>Where the value's numbers start in a row; -1 for a choice, which has none.</summary>
    public static int GetOffset(int value)
    {
        return Offsets[value];
    }

    /// <summary>How many numbers the value takes: one, three for a colour or a direction, none for a choice.</summary>
    public static int GetWidth(int value)
    {
        MoodValueKindType kind = Kinds[value];
        if (kind == MoodValueKindType.Number)
        {
            return 1;
        }

        if (kind == MoodValueKindType.Color || kind == MoodValueKindType.Direction)
        {
            return 3;
        }

        return 0;
    }

    /// <summary>Writes every value of the sample into the Engine's mood.</summary>
    public static void Write(MoodSample sample, LightingMood mood)
    {
        float[] numbers = sample.Numbers;
        int at = 0;
        mood.SunDirection = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.Ambient = numbers[at];
        at++;
        mood.SunShadowDistance = numbers[at];
        at++;
        mood.SunAngle = numbers[at];
        at++;
        mood.SunColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.SunIntensity = numbers[at];
        at++;
        mood.MoonDirection = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.MoonColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.MoonIntensity = numbers[at];
        at++;
        mood.SkyZenith = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.SkyHorizon = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.SkyGround = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.HorizonSoftness = numbers[at];
        at++;
        mood.SunDiscSize = numbers[at];
        at++;
        mood.SunDiscIntensity = numbers[at];
        at++;
        mood.SunGlow = numbers[at];
        at++;
        mood.SunGlowSize = numbers[at];
        at++;
        mood.MoonDiscSize = numbers[at];
        at++;
        mood.MoonDiscIntensity = numbers[at];
        at++;
        mood.MoonCorona = numbers[at];
        at++;
        mood.StarPole = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.StarIntensity = numbers[at];
        at++;
        mood.SkyMaskStrength = numbers[at];
        at++;
        mood.SkyBandColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.FogDensity = numbers[at];
        at++;
        mood.FogColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.FogAnisotropy = numbers[at];
        at++;
        mood.FogHeight = numbers[at];
        at++;
        mood.FogHeightFalloff = numbers[at];
        at++;
        mood.FogRange = numbers[at];
        at++;
        mood.FogNoise = numbers[at];
        at++;
        mood.FogNoiseScale = numbers[at];
        at++;
        mood.FogWind = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.FogWindSpeed = numbers[at];
        at++;
        mood.BeamIntensity = numbers[at];
        at++;
        mood.BeamHeight = numbers[at];
        at++;
        mood.BeamColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.Rain = numbers[at];
        at++;
        mood.Dust = numbers[at];
        at++;
        mood.HazeDensity = numbers[at];
        at++;
        mood.HazeStart = numbers[at];
        at++;
        mood.HazeMax = numbers[at];
        at++;
        mood.HazeHeight = numbers[at];
        at++;
        mood.HazeHeightFalloff = numbers[at];
        at++;
        mood.HazeColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.HazeFromSky = numbers[at];
        at++;
        mood.AmbientOcclusion = numbers[at];
        at++;
        mood.AmbientOcclusionRadius = numbers[at];
        at++;
        mood.Reflection = sample.Reflection;
        mood.ReflectionIntensity = numbers[at];
        at++;
        mood.ContactShadowLength = numbers[at];
        at++;
        mood.ShadowDarkness = numbers[at];
        at++;
        mood.ShadowColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.Bloom = numbers[at];
        at++;
        mood.BloomRadius = numbers[at];
        at++;
        mood.Dirt = sample.Dirt;
        mood.DirtAmount = numbers[at];
        at++;
        mood.VignetteIntensity = numbers[at];
        at++;
        mood.VignetteRadius = numbers[at];
        at++;
        mood.VignetteSoftness = numbers[at];
        at++;
        mood.VignetteRoundness = numbers[at];
        at++;
        mood.VignetteColor = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.Flare = sample.Flare;
        mood.FlareIntensity = numbers[at];
        at++;
        mood.FlareThreshold = numbers[at];
        at++;
        mood.FlareThresholdRange = numbers[at];
        at++;
        mood.Exposure = numbers[at];
        at++;
        mood.Contrast = numbers[at];
        at++;
        mood.Power = numbers[at];
        at++;
        mood.Saturation = numbers[at];
        at++;
        mood.Tint = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.Tonemapper = sample.Tonemapper;
        mood.WhitePoint = numbers[at];
        at++;
        mood.Canvas = sample.Canvas;
        mood.CanvasTiling = numbers[at];
        at++;
        mood.CanvasIntensity = numbers[at];
        at++;
        mood.CanvasTint = new Vector3(numbers[at], numbers[at + 1], numbers[at + 2]);
        at += 3;
        mood.SkyFieldOfView = numbers[at];
        at++;
        mood.DepthNearStart = numbers[at];
        at++;
        mood.DepthNearEnd = numbers[at];
        at++;
        mood.DepthNearAmount = numbers[at];
        at++;
        mood.DepthNearBurn = numbers[at];
        at++;
        mood.DepthFarStart = numbers[at];
        at++;
        mood.DepthFarEnd = numbers[at];
        at++;
        mood.DepthFarAmount = numbers[at];
        at++;
    }

    /// <summary>Reads every value of the Engine's mood into the sample.</summary>
    public static void Read(LightingMood mood, MoodSample sample)
    {
        float[] numbers = sample.Numbers;
        int at = 0;
        PutVector(numbers, at, mood.SunDirection);
        at += 3;
        numbers[at] = mood.Ambient;
        at++;
        numbers[at] = mood.SunShadowDistance;
        at++;
        numbers[at] = mood.SunAngle;
        at++;
        PutVector(numbers, at, mood.SunColor);
        at += 3;
        numbers[at] = mood.SunIntensity;
        at++;
        PutVector(numbers, at, mood.MoonDirection);
        at += 3;
        PutVector(numbers, at, mood.MoonColor);
        at += 3;
        numbers[at] = mood.MoonIntensity;
        at++;
        PutVector(numbers, at, mood.SkyZenith);
        at += 3;
        PutVector(numbers, at, mood.SkyHorizon);
        at += 3;
        PutVector(numbers, at, mood.SkyGround);
        at += 3;
        numbers[at] = mood.HorizonSoftness;
        at++;
        numbers[at] = mood.SunDiscSize;
        at++;
        numbers[at] = mood.SunDiscIntensity;
        at++;
        numbers[at] = mood.SunGlow;
        at++;
        numbers[at] = mood.SunGlowSize;
        at++;
        numbers[at] = mood.MoonDiscSize;
        at++;
        numbers[at] = mood.MoonDiscIntensity;
        at++;
        numbers[at] = mood.MoonCorona;
        at++;
        PutVector(numbers, at, mood.StarPole);
        at += 3;
        numbers[at] = mood.StarIntensity;
        at++;
        numbers[at] = mood.SkyMaskStrength;
        at++;
        PutVector(numbers, at, mood.SkyBandColor);
        at += 3;
        numbers[at] = mood.FogDensity;
        at++;
        PutVector(numbers, at, mood.FogColor);
        at += 3;
        numbers[at] = mood.FogAnisotropy;
        at++;
        numbers[at] = mood.FogHeight;
        at++;
        numbers[at] = mood.FogHeightFalloff;
        at++;
        numbers[at] = mood.FogRange;
        at++;
        numbers[at] = mood.FogNoise;
        at++;
        numbers[at] = mood.FogNoiseScale;
        at++;
        PutVector(numbers, at, mood.FogWind);
        at += 3;
        numbers[at] = mood.FogWindSpeed;
        at++;
        numbers[at] = mood.BeamIntensity;
        at++;
        numbers[at] = mood.BeamHeight;
        at++;
        PutVector(numbers, at, mood.BeamColor);
        at += 3;
        numbers[at] = mood.Rain;
        at++;
        numbers[at] = mood.Dust;
        at++;
        numbers[at] = mood.HazeDensity;
        at++;
        numbers[at] = mood.HazeStart;
        at++;
        numbers[at] = mood.HazeMax;
        at++;
        numbers[at] = mood.HazeHeight;
        at++;
        numbers[at] = mood.HazeHeightFalloff;
        at++;
        PutVector(numbers, at, mood.HazeColor);
        at += 3;
        numbers[at] = mood.HazeFromSky;
        at++;
        numbers[at] = mood.AmbientOcclusion;
        at++;
        numbers[at] = mood.AmbientOcclusionRadius;
        at++;
        sample.Reflection = mood.Reflection;
        numbers[at] = mood.ReflectionIntensity;
        at++;
        numbers[at] = mood.ContactShadowLength;
        at++;
        numbers[at] = mood.ShadowDarkness;
        at++;
        PutVector(numbers, at, mood.ShadowColor);
        at += 3;
        numbers[at] = mood.Bloom;
        at++;
        numbers[at] = mood.BloomRadius;
        at++;
        sample.Dirt = mood.Dirt;
        numbers[at] = mood.DirtAmount;
        at++;
        numbers[at] = mood.VignetteIntensity;
        at++;
        numbers[at] = mood.VignetteRadius;
        at++;
        numbers[at] = mood.VignetteSoftness;
        at++;
        numbers[at] = mood.VignetteRoundness;
        at++;
        PutVector(numbers, at, mood.VignetteColor);
        at += 3;
        sample.Flare = mood.Flare;
        numbers[at] = mood.FlareIntensity;
        at++;
        numbers[at] = mood.FlareThreshold;
        at++;
        numbers[at] = mood.FlareThresholdRange;
        at++;
        numbers[at] = mood.Exposure;
        at++;
        numbers[at] = mood.Contrast;
        at++;
        numbers[at] = mood.Power;
        at++;
        numbers[at] = mood.Saturation;
        at++;
        PutVector(numbers, at, mood.Tint);
        at += 3;
        sample.Tonemapper = mood.Tonemapper;
        numbers[at] = mood.WhitePoint;
        at++;
        sample.Canvas = mood.Canvas;
        numbers[at] = mood.CanvasTiling;
        at++;
        numbers[at] = mood.CanvasIntensity;
        at++;
        PutVector(numbers, at, mood.CanvasTint);
        at += 3;
        numbers[at] = mood.SkyFieldOfView;
        at++;
        numbers[at] = mood.DepthNearStart;
        at++;
        numbers[at] = mood.DepthNearEnd;
        at++;
        numbers[at] = mood.DepthNearAmount;
        at++;
        numbers[at] = mood.DepthNearBurn;
        at++;
        numbers[at] = mood.DepthFarStart;
        at++;
        numbers[at] = mood.DepthFarEnd;
        at++;
        numbers[at] = mood.DepthFarAmount;
        at++;
    }

    private static void Add(string name, MoodValueKindType kind, MoodOwnerType owner)
    {
        int value = _added;
        Names[value] = name;
        Kinds[value] = kind;
        Owners[value] = owner;
        Offsets[value] = -1;
        if (kind == MoodValueKindType.Number)
        {
            Offsets[value] = _floats;
            _floats++;
        }
        else if (kind == MoodValueKindType.Color || kind == MoodValueKindType.Direction)
        {
            Offsets[value] = _floats;
            _floats += 3;
        }

        ByName.Add(name, value);
        _added++;
    }

    private static void PutVector(float[] numbers, int at, Vector3 value)
    {
        numbers[at] = value.X;
        numbers[at + 1] = value.Y;
        numbers[at + 2] = value.Z;
    }
}
