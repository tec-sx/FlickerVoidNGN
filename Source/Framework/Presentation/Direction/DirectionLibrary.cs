using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Graphics.Rendering.Lens;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Moods;
using Straylight.Framework.Presentation.Direction.Sequences;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>
/// Every mood, lens, flare and sequence file read so far, by path, through the Engine's Resource Manager.
/// What can't be found or read is logged once and kept as nothing; a value a file names wrongly is told and left out. A changed file
/// of these kinds makes the library forget what it read, and moves <see cref="Version"/> on, so the next use reads it again.
/// Textures are loaded only with the Engine's graphics; without them a mood keeps the texture's path unread.
/// </summary>
public sealed class DirectionLibrary : IDisposable
{
    public const string FlareExtension = ".slflare";

    private const int MaxNameBytes = 64;

    private readonly ResourceManager _resources;
    private readonly TagRegistry _tags;
    private readonly LogCategory _log;
    private readonly bool _textures;
    private readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, MoodFile?> _moods = new Dictionary<string, MoodFile?>(ResourcePath.Comparer);
    private readonly Dictionary<string, Lens?> _lenses = new Dictionary<string, Lens?>(ResourcePath.Comparer);
    private readonly Dictionary<string, LensFlare?> _flares = new Dictionary<string, LensFlare?>(ResourcePath.Comparer);
    private readonly Dictionary<string, Sequence?> _sequences = new Dictionary<string, Sequence?>(ResourcePath.Comparer);
    private readonly Dictionary<string, TextureHandle> _loadedTextures = new Dictionary<string, TextureHandle>(ResourcePath.Comparer);
    private readonly List<string> _problems = new List<string>();
    private int _version;

    internal DirectionLibrary(ResourceManager resources, TagRegistry tags, bool textures, LogCategory log)
    {
        _resources = resources;
        _tags = tags;
        _textures = textures;
        _log = log;
        _resources.Changed += HandleChanged;
    }

    /// <summary>Counts the changed files that made the library forget what it had read.</summary>
    public int Version
    {
        get
        {
            return _version;
        }
    }

    public void Dispose()
    {
        _resources.Changed -= HandleChanged;
    }

    /// <summary>Reads the file when it is one of the library's, for a check of all the content; false for any other.</summary>
    public bool Check(string path)
    {
        switch (Path.GetExtension(path))
        {
            case MoodFile.Extension:
                FindMood(path);
                return true;
            case Lens.Extension:
                FindLens(path);
                return true;
            case FlareExtension:
                FindFlare(path);
                return true;
            case Sequence.Extension:
                FindSequence(path);
                return true;
            default:
                return false;
        }
    }

    public MoodFile? FindMood(string path)
    {
        MoodFile? mood;
        if (!_moods.TryGetValue(path, out mood))
        {
            mood = ReadMood(path, false);
            _moods[path] = mood;
        }

        return mood;
    }

    public Lens? FindLens(string path)
    {
        Lens? lens;
        if (!_lenses.TryGetValue(path, out lens))
        {
            lens = null;
            MoodFile? values = ReadMood(path, true);
            if (values is not null)
            {
                lens = new Lens(values);
            }

            _lenses[path] = lens;
        }

        return lens;
    }

    public LensFlare? FindFlare(string path)
    {
        LensFlare? flare;
        if (!_flares.TryGetValue(path, out flare))
        {
            flare = ReadFlare(path);
            _flares[path] = flare;
        }

        return flare;
    }

    public Sequence? FindSequence(string path)
    {
        Sequence? sequence;
        if (!_sequences.TryGetValue(path, out sequence))
        {
            sequence = ReadSequence(path);
            _sequences[path] = sequence;
        }

        return sequence;
    }

    /// <summary>A texture's handle, none without the Engine's graphics or when it can't be read (logged once).</summary>
    public TextureHandle FindTexture(string path)
    {
        if (!_textures || path.Length == 0)
        {
            return TextureHandle.None;
        }

        TextureHandle handle;
        if (_loadedTextures.TryGetValue(path, out handle))
        {
            return handle;
        }

        Texture? texture;
        string? problem;
        handle = TextureHandle.None;
        if (_resources.TryLoad<Texture>(path, out texture, out problem))
        {
            handle = texture!.Handle;
        }
        else
        {
            Warn(path + " can't be read, so no texture shows from it: " + problem);
        }

        _loadedTextures[path] = handle;
        return handle;
    }

    /// <summary>Logs the text once for as long as the library keeps what it read.</summary>
    internal void Warn(string text)
    {
        if (_warned.Add(text))
        {
            _log.Write(LogLevel.Warning, text);
        }
    }

    private void WarnProblems()
    {
        for (int i = 0; i < _problems.Count; i++)
        {
            Warn(_problems[i]);
        }
    }

    private MoodFile? ReadMood(string path, bool lens)
    {
        JsonDocument? document = Open(path);
        if (document is null)
        {
            return null;
        }

        using (document)
        {
            MoodFile mood = new MoodFile(path);
            _problems.Clear();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, _problems);
            if (!fields.IsObject)
            {
                Warn(path + " is not an object of mood values, so it sets none.");
                return mood;
            }

            Span<byte> field = stackalloc byte[MaxNameBytes];
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Name.Length > 0 && property.Name[0] == '$')
                {
                    continue;
                }

                int value = MoodValues.Find(property.Name);
                if (value < 0)
                {
                    Warn(path + ": a mood has no value named " + property.Name + ", so it is left out.");
                    continue;
                }

                if (lens && MoodValues.GetOwner(value) != MoodOwnerType.Lens)
                {
                    Warn(path + ": " + property.Name + " is the world's light, not the lens's, so it is left out.");
                    continue;
                }

                if (MoodValues.GetKind(value) == MoodValueKindType.Number && property.Value.ValueKind == JsonValueKind.Number)
                {
                    int length = Encoding.UTF8.GetBytes(property.Name, field);
                    float lowest = MoodValues.GetLowest(value);
                    float highest = MoodValues.GetHighest(value);
                    float number = fields.Number(field.Slice(0, length), float.NaN, lowest, highest);
                    if (!float.IsNaN(number))
                    {
                        mood.Values.SetNumber(value, number);
                        mood.Name(value);
                    }
                }
                else if (ReadValue(mood.Values, value, property.Value))
                {
                    mood.Name(value);
                }
                else
                {
                    Warn(path + ": " + property.Name + " is not a " + DescribeKind(value) + ", so it is left out.");
                }
            }

            WarnProblems();
            return mood;
        }
    }

    private bool ReadValue(MoodSample into, int value, JsonElement data)
    {
        MoodValueKindType kind = MoodValues.GetKind(value);
        switch (kind)
        {
            case MoodValueKindType.Number:
                return false;
            case MoodValueKindType.Color:
            case MoodValueKindType.Direction:
                Span<float> numbers = stackalloc float[3];
                if (!FieldReader.TryReadNumbers(data, numbers))
                {
                    return false;
                }

                Vector3 vector = new Vector3(numbers[0], numbers[1], numbers[2]);

                if (kind == MoodValueKindType.Direction)
                {
                    if (vector.LengthSquared() < 1e-12f)
                    {
                        return false;
                    }

                    vector = Vector3.Normalize(vector);
                }

                into.SetVector(value, vector);
                return true;
            case MoodValueKindType.Texture:
                if (data.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                TextureHandle texture = FindTexture(data.GetString()!);
                if (value == MoodValues.Reflection)
                {
                    into.Reflection = texture;
                }
                else if (value == MoodValues.Dirt)
                {
                    into.Dirt = texture;
                }
                else
                {
                    into.Canvas = texture;
                }

                return true;
            case MoodValueKindType.Flare:
                if (data.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                into.Flare = FindFlare(data.GetString()!);
                return true;
            default:
                Tonemapper tonemapper;
                if (!TryReadTonemapper(data, out tonemapper))
                {
                    return false;
                }

                into.Tonemapper = tonemapper;
                return true;
        }
    }

    private static string DescribeKind(int value)
    {
        switch (MoodValues.GetKind(value))
        {
            case MoodValueKindType.Number:
                return "number";
            case MoodValueKindType.Color:
                return "colour of three numbers";
            case MoodValueKindType.Direction:
                return "direction of three numbers";
            case MoodValueKindType.Tonemapper:
                return "tonemapper (none, uncharted2 or aces)";
            default:
                return "path";
        }
    }

    private static bool TryReadTonemapper(JsonElement data, out Tonemapper tonemapper)
    {
        tonemapper = Tonemapper.Uncharted2;
        if (data.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        string text = data.GetString()!;
        if (string.Equals(text, "none", StringComparison.OrdinalIgnoreCase))
        {
            tonemapper = Tonemapper.None;
            return true;
        }

        if (string.Equals(text, "uncharted2", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(text, "aces", StringComparison.OrdinalIgnoreCase))
        {
            tonemapper = Tonemapper.Aces;
            return true;
        }

        return false;
    }

    private LensFlare? ReadFlare(string path)
    {
        JsonDocument? document = Open(path);
        if (document is null)
        {
            return null;
        }

        using (document)
        {
            _problems.Clear();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, _problems);
            LensFlare flare = new LensFlare();
            JsonElement ghosts;
            if (fields.TryGetList("ghosts"u8, out ghosts))
            {
                int count = 0;
                foreach (JsonElement ghost in ghosts.EnumerateArray())
                {
                    if (count == LensFlare.MaxGhosts)
                    {
                        fields.Tell("ghosts"u8, "has more than the " + LensFlare.MaxGhosts + " a flare draws, so the rest are left out.");
                        break;
                    }

                    FieldReader ghostFields = fields.Over(ghost, path + "'s ghost " + count);
                    float scale = ghostFields.Number("scale"u8, 1);
                    Vector3 color = ghostFields.Vector("color"u8, Vector3.One);
                    flare.SetGhost(count, scale, color);
                    count++;
                }

                flare.GhostCount = count;
            }

            flare.ChromaShift = fields.Number("chromaShift"u8, flare.ChromaShift);
            flare.EdgeFade = fields.Number("edgeFade"u8, flare.EdgeFade);
            flare.HaloRadius = fields.Number("haloRadius"u8, flare.HaloRadius);
            flare.HaloWidth = fields.Number("haloWidth"u8, flare.HaloWidth);
            flare.HaloIntensity = fields.Number("haloIntensity"u8, flare.HaloIntensity);
            flare.HaloChroma = fields.Number("haloChroma"u8, flare.HaloChroma);
            flare.CenterColor = fields.Vector("centerColor"u8, flare.CenterColor);
            flare.EdgeColor = fields.Vector("edgeColor"u8, flare.EdgeColor);
            flare.GlareIntensity = fields.Number("glareIntensity"u8, flare.GlareIntensity);
            flare.GlareThreshold = fields.Number("glareThreshold"u8, flare.GlareThreshold);
            flare.GlareLength = fields.Number("glareLength"u8, flare.GlareLength);
            flare.GlareWidth = fields.Number("glareWidth"u8, flare.GlareWidth);
            flare.GlareAngle = fields.Number("glareAngle"u8, flare.GlareAngle);
            fields.TellUnread();
            WarnProblems();
            return flare;
        }
    }

    private Sequence? ReadSequence(string path)
    {
        JsonDocument? document = Open(path);
        if (document is null)
        {
            return null;
        }

        using (document)
        {
            _problems.Clear();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, _problems);
            List<SequenceTrack> tracks = new List<SequenceTrack>();
            JsonElement list;
            if (fields.TryGetList("tracks"u8, out list))
            {
                int index = 0;
                foreach (JsonElement item in list.EnumerateArray())
                {
                    FieldReader trackFields = fields.Over(item, path + ": track " + index);
                    SequenceTrack? track = ReadTrack(trackFields);
                    if (track is not null)
                    {
                        tracks.Add(track);
                    }

                    index++;
                }
            }

            float duration = fields.Number("duration"u8, -1);
            if (duration < 0)
            {
                duration = 0;
                for (int i = 0; i < tracks.Count; i++)
                {
                    duration = MathF.Max(duration, tracks[i].GetEnd());
                }
            }

            if (duration > Sequence.MostSeconds)
            {
                _problems.Add(path + " lasts longer than a day, so it ends after one.");
                duration = Sequence.MostSeconds;
            }

            bool skippable = fields.Switch("skippable"u8, false);
            fields.TellUnread();
            WarnProblems();
            return new Sequence(path, duration, skippable, tracks.ToArray());
        }
    }

    private SequenceTrack? ReadTrack(FieldReader fields)
    {
        Tag target = fields.Tag("target"u8, _tags);
        if (target.IsNone)
        {
            fields.TellWhole("names no target, so it is left out.");
            return null;
        }

        EntityId subject = fields.Id("subject"u8);
        Curve[] one = new Curve[1];
        Curve time = Curve.Empty;
        FieldReader curve = fields.Inside("time"u8);
        if (curve.IsObject)
        {
            DirectionReading.ReadCurves(curve, 0, one, float.NegativeInfinity, float.PositiveInfinity);
            time = one[0];
        }

        Curve value = Curve.Empty;
        curve = fields.Inside("value"u8);
        if (curve.IsObject)
        {
            DirectionReading.ReadCurves(curve, 0, one, float.NegativeInfinity, float.PositiveInfinity);
            value = one[0];
        }

        List<SequenceMark> marks = new List<SequenceMark>();
        JsonElement list;
        if (fields.TryGetList("marks"u8, out list))
        {
            foreach (JsonElement mark in list.EnumerateArray())
            {
                FieldReader markFields = fields.Over(mark, fields.Where + "'s mark");
                float at = markFields.Number("time"u8, float.NaN);
                Tag tag = markFields.Tag("mark"u8, _tags);
                if (float.IsNaN(at) || tag.IsNone)
                {
                    markFields.TellWhole("has no time or no tag, so it is left out.");
                    continue;
                }

                int place = marks.Count;
                while (place > 0 && marks[place - 1].Time > at)
                {
                    place--;
                }

                marks.Insert(place, new SequenceMark(at, tag));
            }
        }

        return new SequenceTrack(subject, target, time, value, marks.ToArray());
    }

    private JsonDocument? Open(string path)
    {
        if (!_resources.Exists(path))
        {
            Warn(path + " can't be found, so nothing comes of it.");
            return null;
        }

        try
        {
            using Stream file = _resources.Open(path);
            JsonDocument document = DirectionReading.Parse(file, path);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                Warn(path + " is not a JSON object, so nothing comes of it.");
                return null;
            }

            return document;
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException)
        {
            Warn(path + " can't be read, so nothing comes of it: " + exception.Message);
            return null;
        }
    }

    // Moods hold their flares and textures, so a changed flare or texture makes them read again too.
    private void HandleChanged(string path)
    {
        bool mood = path.EndsWith(MoodFile.Extension, StringComparison.OrdinalIgnoreCase);
        bool lens = path.EndsWith(Lens.Extension, StringComparison.OrdinalIgnoreCase);
        bool flare = path.EndsWith(FlareExtension, StringComparison.OrdinalIgnoreCase);
        bool sequence = path.EndsWith(Sequence.Extension, StringComparison.OrdinalIgnoreCase);
        bool texture = _loadedTextures.ContainsKey(path);
        if (!mood && !lens && !flare && !sequence && !texture)
        {
            return;
        }

        if (mood || flare || texture)
        {
            _moods.Clear();
        }

        if (lens || flare || texture)
        {
            _lenses.Clear();
        }

        if (texture)
        {
            _loadedTextures.Remove(path);
        }

        if (flare)
        {
            _flares.Clear();
        }

        if (sequence)
        {
            _sequences.Clear();
        }

        _warned.Clear();
        _version++;
    }
}
