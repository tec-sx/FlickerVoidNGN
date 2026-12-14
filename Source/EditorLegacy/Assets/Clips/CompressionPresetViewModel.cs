using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>
/// The Preset tab (board 7): a compression preset's tolerance, joint masks, keys and the clips it applies to; a preset file's are
/// edited, each edit one undo step kept unsaved, while the engine's presets only show theirs.
/// </summary>
public sealed partial class CompressionPresetViewModel : ObservableObject
{
    /// <summary>The rates Keys offers, in frames a second: the source's, 30 and 15.</summary>
    public static ImmutableArray<int> Rates { get; } = [0, 30, 15];

    private const float Millimetres = 1000;
    private const float Centimetres = 100;

    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    private readonly UnsavedContent? _content;
    private CompressionPresetFile _file;

    /// <summary>Throws <see cref="InvalidDataException"/> when the file can't be read.</summary>
    public CompressionPresetViewModel(UnsavedContent content, string path, IReadOnlyList<string> maskChoices)
    {
        _content = content;
        Path = path;
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        MaskChoices = maskChoices;
        _file = ReadFile();
        ReadMasks();
    }

    private CompressionPresetViewModel(CompressionSettings settings)
    {
        Path = "";
        Name = settings.Name;
        MaskChoices = [];
        _file = new CompressionPresetFile
        {
            LargestError = settings.Tolerance * Millimetres,
            MeasuredAt = settings.PointDistance * Centimetres,
            Rotation = float.RadiansToDegrees(settings.Rotation),
            Rate = settings.Rate,
            RemoveKeys = settings.FoldRest,
            DropConstant = settings.KeepStill,
            Curves = settings.ReduceCurves ? CurveKeeping.Reduce : CurveKeeping.Keep,
        };
    }

    /// <summary>Raised after each edit and reload, for the dock to measure the clip again.</summary>
    public event Action? Changed;

    /// <summary>The preset file's content path; empty for an engine preset.</summary>
    public string Path { get; }

    public string Name { get; }

    /// <summary>Whether this is one of the engine's presets, which can't be edited.</summary>
    public bool IsReadOnly => _content is null;

    public bool IsEditable => !IsReadOnly;

    /// <summary>The masks of the project's skeletons, which Add mask offers.</summary>
    public IReadOnlyList<string> MaskChoices { get; }

    public ObservableCollection<PresetMaskViewModel> Masks { get; } = [];

    public IReadOnlyList<string> AppliesTo => _file.AppliesTo;

    /// <summary>The largest error, in millimetres.</summary>
    public double LargestError
    {
        get => _file.LargestError;
        set => Write("largestError", JsonValue.Create((float)value));
    }

    /// <summary>How far out from a joint its points are measured, in centimetres.</summary>
    public double MeasuredAt
    {
        get => _file.MeasuredAt;
        set => Write("measuredAt", JsonValue.Create((float)value));
    }

    /// <summary>The largest turn, in degrees.</summary>
    public double Rotation
    {
        get => _file.Rotation;
        set => Write("rotation", JsonValue.Create((float)value));
    }

    /// <summary>The rate kept, as an index of <see cref="Rates"/>; a rate the file names that isn't offered shows as the source's.</summary>
    public int RateIndex
    {
        get => Math.Max(0, Rates.IndexOf(_file.Rate));
        set => Write("rate", JsonValue.Create(Rates[Math.Clamp(value, 0, Rates.Length - 1)]));
    }

    public bool RemoveKeys
    {
        get => _file.RemoveKeys;
        set => Write("removeKeys", JsonValue.Create(value));
    }

    public bool DropConstant
    {
        get => _file.DropConstant;
        set => Write("dropConstant", JsonValue.Create(value));
    }

    /// <summary>How curves are kept, as an index: 0 keeps every frame as recorded, 1 reduces them to the keys within the tolerance.</summary>
    public int CurvesIndex
    {
        get => (int)_file.Curves;
        set
        {
            CurveKeeping keeping = value == 1 ? CurveKeeping.Reduce : CurveKeeping.Keep;
            Write("curves", JsonValue.Create(keeping.ToString()));
        }
    }

    /// <summary>The preset of one of the engine's, shown as a preset file would write it.</summary>
    public static CompressionPresetViewModel ForEngine(CompressionSettings settings) => new(settings);

    /// <summary>Reads the file again, after an undo, a discard or a change on disk.</summary>
    public void Reload()
    {
        if (_content is null)
        {
            return;
        }

        _file = ReadFile();
        ReadMasks();
        OnPropertyChanged(string.Empty);
        Changed?.Invoke();
    }

    [RelayCommand]
    private void AddMask(string name)
    {
        if (_file.Masks.ContainsKey(name))
        {
            return;
        }

        Edit(json => MaskObject(json)[name] = 1f);
    }

    [RelayCommand]
    private void RemoveMask(string name) => Edit(json => MaskObject(json).Remove(name));

    [RelayCommand]
    private void AddAppliesTo(string entry)
    {
        if (entry.Length == 0 || _file.AppliesTo.Contains(entry))
        {
            return;
        }

        Edit(json => AppliesToList(json).Add(entry));
    }

    [RelayCommand]
    private void RemoveAppliesTo(string entry)
    {
        Edit(json =>
        {
            JsonArray list = AppliesToList(json);
            JsonNode? found = list.FirstOrDefault(node => node is JsonValue value && value.TryGetValue(out string? named) && named == entry);
            list.Remove(found);
        });
    }

    private void WriteMask(string name, double multiplier) => Edit(json => MaskObject(json)[name] = (float)multiplier);

    private void Write(string property, JsonNode value) => Edit(json => json[property] = value);

    private void Edit(Action<JsonObject> change)
    {
        if (_content is null)
        {
            return;
        }

        JsonObject json = ReadJson();
        change(json);
        string text = json.ToJsonString(WriteOptions);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        _content.Edit(Path, bytes);
        Reload();
    }

    private static JsonObject MaskObject(JsonObject json)
    {
        if (json["masks"] is JsonObject masks)
        {
            return masks;
        }

        JsonObject made = [];
        json["masks"] = made;
        return made;
    }

    private static JsonArray AppliesToList(JsonObject json)
    {
        if (json["appliesTo"] is JsonArray list)
        {
            return list;
        }

        JsonArray made = [];
        json["appliesTo"] = made;
        return made;
    }

    /// <summary>Shows the file's masks, keeping the rows of those already shown so an edit in one keeps its place.</summary>
    private void ReadMasks()
    {
        List<string> names = [.. _file.Masks.Keys];
        if (Masks.Select(static mask => mask.Name).SequenceEqual(names))
        {
            foreach (PresetMaskViewModel mask in Masks)
            {
                mask.Read(_file.Masks[mask.Name]);
            }

            return;
        }

        Masks.Clear();
        foreach (string name in names)
        {
            Masks.Add(new PresetMaskViewModel(name, _file.Masks[name], WriteMask));
        }
    }

    private CompressionPresetFile ReadFile()
    {
        JsonObject json = ReadJson();
        try
        {
            return json.Deserialize(AnimationJsonContext.Default.CompressionPresetFile) ?? new CompressionPresetFile();
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not a compression preset: {exception.Message}", exception);
        }
    }

    private JsonObject ReadJson()
    {
        byte[] bytes = _content!.Read(Path);
        try
        {
            JsonNode? node = JsonNode.Parse(bytes, documentOptions: ReadOptions);
            if (node is null)
            {
                return [];
            }

            if (node is not JsonObject json)
            {
                throw new InvalidDataException($"{Path} is not a JSON object.");
            }

            return json;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{Path} is not valid JSON: {exception.Message}", exception);
        }
    }
}
