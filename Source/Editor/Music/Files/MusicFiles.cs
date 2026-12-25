using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Setups.Files;

namespace Straylight.Editor.Music.Files;

/// <summary>
/// Reads and writes <c>.slmusic</c> files as the editor holds them: the Music extension's format (a layer's scatter as one object,
/// a shot's blocks as bars), with what only the editor reads kept beside it (a layer's icon and group, a cue's colour and triggers,
/// a shot's triggers), which the game skips. <see cref="Options"/> gives the forms each part's fields.
/// </summary>
public static class MusicFiles
{
    private static readonly string[] ScatterFields = ["scatters", "scatterSounds", "scatterOrder", "scatterSeed", "everyMin", "everyMax", "nearDistance", "farDistance"];

    /// <summary>The parts' fields for the editor's forms, by the names the file gives them.</summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions(false);

    private static JsonSerializerOptions FileOptions { get; } = CreateOptions(true);

    /// <summary>The arrangement the bytes hold; throws <see cref="InvalidDataException"/> when they are not one.</summary>
    public static MusicArrangement Read(byte[] bytes)
    {
        try
        {
            MusicArrangement? arrangement = JsonSerializer.Deserialize<MusicArrangement>(bytes, FileOptions);
            return arrangement ?? new MusicArrangement();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    /// <summary>The arrangement as the indented JSON of its file, ending in a new line.</summary>
    public static byte[] Write(MusicArrangement arrangement)
    {
        string text = JsonSerializer.Serialize(arrangement, FileOptions);
        return Encoding.UTF8.GetBytes(text + "\n");
    }

    /// <summary>The mix the bytes hold; throws <see cref="InvalidDataException"/> when they are not one.</summary>
    public static MixSet ReadMix(byte[] bytes)
    {
        try
        {
            MixSet? mix = JsonSerializer.Deserialize<MixSet>(bytes, FileOptions);
            if (mix is null)
            {
                return new MixSet();
            }

            return mix;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    /// <summary>The mix as the indented JSON of its file, ending in a new line.</summary>
    public static byte[] WriteMix(MixSet mix)
    {
        string text = JsonSerializer.Serialize(mix, FileOptions);
        return Encoding.UTF8.GetBytes(text + "\n");
    }

    /// <summary>A copy sharing nothing with the original, as its file would read back.</summary>
    public static T Copy<T>(T part)
    {
        string text = JsonSerializer.Serialize(part, FileOptions);
        return JsonSerializer.Deserialize<T>(text, FileOptions)!;
    }

    private static JsonSerializerOptions CreateOptions(bool file)
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.ReadCommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        options.WriteIndented = true;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        options.Converters.Add(new MusicTagConverter());
        options.Converters.Add(new SetupValueConverter(null));
        DefaultJsonTypeInfoResolver resolver = new DefaultJsonTypeInfoResolver();
        if (file)
        {
            options.Converters.Add(new MusicShotBlockConverter());
            resolver.Modifiers.Add(GatherScatter);
        }

        options.TypeInfoResolver = resolver;
        options.MakeReadOnly();
        return options;
    }

    /// <summary>A layer's scatter settings go in the file as one <c>scatter</c> object, written only for a layer that scatters.</summary>
    private static void GatherScatter(JsonTypeInfo info)
    {
        if (info.Type != typeof(MusicLayer))
        {
            return;
        }

        for (int index = info.Properties.Count - 1; index >= 0; index--)
        {
            if (Array.IndexOf(ScatterFields, info.Properties[index].Name) >= 0)
            {
                info.Properties.RemoveAt(index);
            }
        }

        JsonPropertyInfo scatter = info.CreateJsonPropertyInfo(typeof(MusicScatter), "scatter");
        scatter.Get = GetScatter;
        scatter.Set = SetScatter;
        info.Properties.Add(scatter);
    }

    private static object? GetScatter(object layer)
    {
        MusicLayer owner = (MusicLayer)layer;
        if (!owner.Scatters)
        {
            return null;
        }

        MusicScatter scatter = new MusicScatter();
        scatter.Sounds = owner.ScatterSounds;
        scatter.Order = owner.ScatterOrder;
        scatter.Seed = owner.ScatterSeed;
        scatter.EveryMin = owner.EveryMin;
        scatter.EveryMax = owner.EveryMax;
        scatter.Near = owner.NearDistance;
        scatter.Far = owner.FarDistance;
        return scatter;
    }

    private static void SetScatter(object layer, object? value)
    {
        MusicLayer owner = (MusicLayer)layer;
        MusicScatter? scatter = value as MusicScatter;
        if (scatter is null)
        {
            owner.Scatters = false;
            return;
        }

        owner.Scatters = true;
        owner.ScatterSounds = scatter.Sounds;
        owner.ScatterOrder = scatter.Order;
        owner.ScatterSeed = scatter.Seed;
        owner.EveryMin = scatter.EveryMin;
        owner.EveryMax = scatter.EveryMax;
        owner.NearDistance = scatter.Near;
        owner.FarDistance = scatter.Far;
    }
}
