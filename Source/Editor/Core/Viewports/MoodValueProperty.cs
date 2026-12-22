using System;
using System.ComponentModel.DataAnnotations;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Straylight.Engine.Managers.Graphics.Rendering.Post;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Presentation.Direction;
using Straylight.Framework.Presentation.Direction.Moods;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// One value of a lighting mood as a field, over the mood's values by name: shown as the mood names it, else as the Engine's default,
/// and written as a mood file writes it. A file keeps every value set; the default mood keeps only those that differ from the defaults.
/// Ranges, colours and files are the old mood's attributes.
/// </summary>
public sealed class MoodValueProperty : IEditableValue
{
    private static readonly MoodSample Defaults = MoodSample.CreateDefaults();

    private readonly JsonObject _mood;
    private readonly int _value;
    private readonly string _name;
    private readonly bool _sparse;
    private readonly Action _edited;
    private readonly MoodValueKindType _kind;
    private readonly Attribute? _attribute;

    public MoodValueProperty(JsonObject mood, int value, bool sparse, Action edited)
    {
        _mood = mood;
        _value = value;
        _name = MoodValues.GetName(value);
        _sparse = sparse;
        _edited = edited;
        _kind = MoodValues.GetKind(value);
        _attribute = FindAttribute(value);
        Label = DisplayNames.FromIdentifier(_name);
    }

    public string Label { get; }

    public Type Type
    {
        get
        {
            switch (_kind)
            {
                case MoodValueKindType.Number:
                    return typeof(float);
                case MoodValueKindType.Color:
                case MoodValueKindType.Direction:
                    return typeof(Vector3);
                case MoodValueKindType.Tonemapper:
                    return typeof(Tonemapper);
                default:
                    return typeof(string);
            }
        }
    }

    public bool CanWrite
    {
        get { return true; }
    }

    public bool AcceptsNull
    {
        get { return _kind == MoodValueKindType.Texture || _kind == MoodValueKindType.Flare; }
    }

    public JsonSerializerOptions? Options
    {
        get { return null; }
    }

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return _attribute as TAttribute;
    }

    public object? Get()
    {
        JsonNode? node = _mood[_name];
        switch (_kind)
        {
            case MoodValueKindType.Number:
                float number;
                if (TryReadNumber(node, out number))
                {
                    return number;
                }

                return Defaults.GetNumber(_value);
            case MoodValueKindType.Color:
            case MoodValueKindType.Direction:
                Vector3 vector;
                if (TryReadVector(node, out vector))
                {
                    return vector;
                }

                return Defaults.GetVector(_value);
            case MoodValueKindType.Tonemapper:
                string? word = ReadText(node);
                return ReadTonemapper(word);
            default:
                return ReadText(node);
        }
    }

    public void Set(object? value)
    {
        if (_sparse && IsDefault(value))
        {
            _mood.Remove(_name);
        }
        else
        {
            JsonNode? written = Write(value);
            if (written is null)
            {
                _mood.Remove(_name);
            }
            else
            {
                _mood[_name] = written;
            }
        }

        _edited();
    }

    public string ToJson(object? value)
    {
        JsonNode? written = Write(value);
        if (written is null)
        {
            return "null";
        }

        return written.ToJsonString();
    }

    private bool IsDefault(object? value)
    {
        switch (_kind)
        {
            case MoodValueKindType.Number:
                return value is float && (float)value == Defaults.GetNumber(_value);
            case MoodValueKindType.Color:
            case MoodValueKindType.Direction:
                return value is Vector3 && (Vector3)value == Defaults.GetVector(_value);
            case MoodValueKindType.Tonemapper:
                return value is Tonemapper && (Tonemapper)value == Defaults.Tonemapper;
            default:
                string? text = value as string;
                return string.IsNullOrEmpty(text);
        }
    }

    private JsonNode? Write(object? value)
    {
        switch (_kind)
        {
            case MoodValueKindType.Number:
                float number = Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture);
                return JsonValue.Create(number);
            case MoodValueKindType.Color:
            case MoodValueKindType.Direction:
                Vector3 vector = (Vector3)value!;
                JsonArray array = new JsonArray();
                array.Add(vector.X);
                array.Add(vector.Y);
                array.Add(vector.Z);
                return array;
            case MoodValueKindType.Tonemapper:
                Tonemapper tonemapper = (Tonemapper)value!;
                string word = WriteTonemapper(tonemapper);
                return JsonValue.Create(word);
            default:
                string? text = value as string;
                if (string.IsNullOrEmpty(text))
                {
                    return null;
                }

                return JsonValue.Create(text);
        }
    }

    private static bool TryReadNumber(JsonNode? node, out float number)
    {
        number = 0;
        JsonValue? value = node as JsonValue;
        if (value is null)
        {
            return false;
        }

        return value.TryGetValue<float>(out number);
    }

    private static bool TryReadVector(JsonNode? node, out Vector3 vector)
    {
        vector = Vector3.Zero;
        JsonArray? array = node as JsonArray;
        if (array is null || array.Count != 3)
        {
            return false;
        }

        float x;
        float y;
        float z;
        if (!TryReadNumber(array[0], out x) || !TryReadNumber(array[1], out y) || !TryReadNumber(array[2], out z))
        {
            return false;
        }

        vector = new Vector3(x, y, z);
        return true;
    }

    private static string? ReadText(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        string? text;
        if (value is not null && value.TryGetValue<string>(out text))
        {
            return text;
        }

        return null;
    }

    private static Tonemapper ReadTonemapper(string? word)
    {
        if (string.Equals(word, "none", StringComparison.OrdinalIgnoreCase))
        {
            return Tonemapper.None;
        }

        if (string.Equals(word, "aces", StringComparison.OrdinalIgnoreCase))
        {
            return Tonemapper.Aces;
        }

        if (string.Equals(word, "uncharted2", StringComparison.OrdinalIgnoreCase))
        {
            return Tonemapper.Uncharted2;
        }

        return Defaults.Tonemapper;
    }

    private static string WriteTonemapper(Tonemapper tonemapper)
    {
        switch (tonemapper)
        {
            case Tonemapper.None:
                return "none";
            case Tonemapper.Aces:
                return "aces";
            default:
                return "uncharted2";
        }
    }

    /// <summary>The old LightingMood's [Range], [Color] and [ContentFile] attributes, value by value, which the Day dock's fields keep too.</summary>
    internal static Attribute? FindAttribute(int value)
    {
        switch (value)
        {
            case MoodValues.Ambient:
            case MoodValues.HorizonSoftness:
            case MoodValues.SkyMaskStrength:
            case MoodValues.FogNoise:
            case MoodValues.Rain:
            case MoodValues.Dust:
            case MoodValues.HazeDensity:
            case MoodValues.HazeMax:
            case MoodValues.HazeFromSky:
            case MoodValues.AmbientOcclusion:
            case MoodValues.ShadowDarkness:
            case MoodValues.Bloom:
            case MoodValues.BloomRadius:
            case MoodValues.DirtAmount:
            case MoodValues.VignetteIntensity:
            case MoodValues.VignetteRoundness:
            case MoodValues.DepthNearAmount:
            case MoodValues.DepthNearBurn:
            case MoodValues.DepthFarAmount:
                return new RangeAttribute(0d, 1d);
            case MoodValues.SunAngle:
            case MoodValues.SunDiscSize:
            case MoodValues.MoonDiscSize:
                return new RangeAttribute(0d, 30d);
            case MoodValues.SunIntensity:
            case MoodValues.MoonIntensity:
            case MoodValues.SunGlow:
            case MoodValues.MoonCorona:
            case MoodValues.StarIntensity:
                return new RangeAttribute(0d, 100d);
            case MoodValues.SunDiscIntensity:
            case MoodValues.MoonDiscIntensity:
                return new RangeAttribute(0d, 1000d);
            case MoodValues.SunGlowSize:
                return new RangeAttribute(0d, 180d);
            case MoodValues.FogAnisotropy:
                return new RangeAttribute(-1d, 1d);
            case MoodValues.FogDensity:
                return new RangeAttribute(0d, 0.2d);
            case MoodValues.FogHeightFalloff:
                return new RangeAttribute(0d, 10d);
            case MoodValues.FogRange:
                return new RangeAttribute(1d, 500d);
            case MoodValues.FogNoiseScale:
                return new RangeAttribute(0.1d, 100d);
            case MoodValues.FogWindSpeed:
                return new RangeAttribute(0d, 20d);
            case MoodValues.BeamIntensity:
            case MoodValues.FlareIntensity:
                return new RangeAttribute(0d, 4d);
            case MoodValues.BeamHeight:
                return new RangeAttribute(0.5d, 60d);
            case MoodValues.VignetteRadius:
                return new RangeAttribute(0d, 2d);
            case MoodValues.VignetteSoftness:
                return new RangeAttribute(0.01d, 2d);
            case MoodValues.FlareThreshold:
            case MoodValues.FlareThresholdRange:
                return new RangeAttribute(0d, 50d);
            case MoodValues.Exposure:
                return new RangeAttribute(0d, 8d);
            case MoodValues.Contrast:
            case MoodValues.Saturation:
                return new RangeAttribute(0d, 3d);
            case MoodValues.Power:
                return new RangeAttribute(0.25d, 3d);
            case MoodValues.WhitePoint:
                return new RangeAttribute(1d, 20d);
            case MoodValues.SkyFieldOfView:
                return new RangeAttribute(1d, 170d);
            case MoodValues.FogColor:
            case MoodValues.BeamColor:
            case MoodValues.HazeColor:
            case MoodValues.VignetteColor:
            case MoodValues.Tint:
            case MoodValues.CanvasTint:
                return new ColorAttribute();
            case MoodValues.Reflection:
            case MoodValues.Dirt:
            case MoodValues.Canvas:
                string[] textures = new string[AssetTypes.Texture.Extensions.Count];
                for (int i = 0; i < textures.Length; i++)
                {
                    textures[i] = AssetTypes.Texture.Extensions[i];
                }

                return new ContentFileAttribute(textures);
            case MoodValues.Flare:
                return new ContentFileAttribute(DirectionLibrary.FlareExtension);
            default:
                return null;
        }
    }
}
