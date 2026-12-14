using System.Globalization;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Compression;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>
/// The Compression dock beside the clip's playback (board 7): the clip's source take compressed with the engine's presets and the
/// project's preset files, each with its size, ratio, largest error and the clips using it; the chosen preset's error per joint
/// over time, largest first; and Use, which gives the clip the chosen preset.
/// </summary>
public sealed partial class ClipCompressionViewModel : ObservableObject
{
    /// <summary>How many joints' lanes the dock shows under the largest error's.</summary>
    public const int ShownJoints = 7;

    /// <summary>An error past this, in metres, is shown as too far: the default preset's millimetre.</summary>
    public const float Allowed = 0.001f;

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    private static readonly CompressionSettings[] EnginePresets = [CompressionSettings.Body, CompressionSettings.Fine, CompressionSettings.Crowd];

    private readonly UnsavedContent _content;
    private readonly ClipToolViewModel _clip;
    private readonly Func<RawClip?> _readSource;
    private readonly Func<string, IReadOnlyCollection<string>> _maskJoints;
    private readonly Dictionary<string, ClipCompressionMeasure> _measures = new(StringComparer.Ordinal);
    private RawClip? _raw;
    private string _measured = "";

    /// <summary>The dock over the clip, measuring its source take with each preset, the presets' masks naming the joints <paramref name="maskJoints"/> gives.</summary>
    public ClipCompressionViewModel(UnsavedContent content, ClipToolViewModel clip, Func<RawClip?> readSource, Func<string, IReadOnlyCollection<string>>? maskJoints = null)
    {
        _content = content;
        _clip = clip;
        _readSource = readSource;
        _maskJoints = maskJoints ?? (static _ => []);
        Compare = new ClipCompareViewModel(this);
        _clip.Document.Changed += OnClipChanged;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<ClipPresetRow> Rows { get; private set; } = [];

    /// <summary>The preset whose errors the lanes show and which Use gives the clip.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UseText), nameof(CanUse))]
    public partial ClipPresetRow? Selected { get; set; }

    /// <summary>Use's label, naming the chosen preset; empty on the source.</summary>
    public bool CanUse => Selected is { IsSource: false };

    public string UseText => Selected is { IsSource: false } row ? $"Use {row.Name} for this clip" : "";

    [ObservableProperty]
    public partial IReadOnlyList<ClipJointError> Joints { get; private set; } = [];

    /// <summary>The largest error of any joint at each frame.</summary>
    [ObservableProperty]
    public partial float[] Largest { get; private set; } = [];

    /// <summary>The largest error of the chosen preset, as the lanes' heading shows it.</summary>
    [ObservableProperty]
    public partial string LargestText { get; private set; } = "";

    /// <summary>Why the source can't be compressed here, such as a model that is missing; empty when it can.</summary>
    [ObservableProperty]
    public partial string Problem { get; private set; } = "";

    /// <summary>The side-by-side view of two presets in the viewport.</summary>
    public ClipCompareViewModel Compare { get; }

    /// <summary>The clip's name, heading its figures in the Preset tab.</summary>
    public string ClipName => _clip.Name;

    /// <summary>The chosen preset's tab, or null on the source.</summary>
    [ObservableProperty]
    public partial CompressionPresetViewModel? Preset { get; private set; }

    /// <summary>The clip's bytes compressed with the chosen preset beside the source's: "18.4 KB of 212 KB".</summary>
    [ObservableProperty]
    public partial string SizeText { get; private set; } = "";

    /// <summary>Where the chosen preset's largest error is: "0.8 mm at hand_r, 1.05 s".</summary>
    [ObservableProperty]
    public partial string ErrorText { get; private set; } = "";

    /// <summary>The keys the chosen preset keeps, a value of each moving part at each frame, beside the source's: "612 of 4,806".</summary>
    [ObservableProperty]
    public partial string KeysText { get; private set; } = "";

    /// <summary>The joints whose parts never move, kept as one value each or the rest pose: "31 of 89 joints".</summary>
    [ObservableProperty]
    public partial string StillText { get; private set; } = "";

    /// <summary>The length of the source take, in seconds, which the lanes span.</summary>
    public double Duration { get; private set; }

    /// <summary>The source's frames a second, which place the lanes' errors in time.</summary>
    public double FrameRate { get; private set; } = 30;

    /// <summary>Compresses the source again with every preset and lists them, keeping the one chosen.</summary>
    public void Refresh()
    {
        _measures.Clear();
        _measured = DescribeCompression(_clip.Document.File);
        RawClip? raw = _readSource();
        _raw = raw;
        if (raw is null)
        {
            Problem = "Source take not found";
            Rows = [];
            Selected = null;
            return;
        }

        Problem = "";
        Duration = raw.Duration;
        FrameRate = raw.FrameRate;
        ClipFile file = _clip.Document.File;
        List<(string Name, string Preset, CompressionSettings Settings, CompressionPresetFile? File)> presets = FindPresets();
        List<(string Path, ClipFile File)> clips = ReadClips();
        int sourceSize = raw.FrameCount * raw.Joints.Length * ClipCompressionMeasure.SourceJointBytes;
        List<ClipPresetRow> rows = [new ClipPresetRow("Source", "", FormatKilobytes(sourceSize), "1.0 ×", "", false, 0)];
        foreach ((string name, string preset, CompressionSettings settings, CompressionPresetFile? presetFile) in presets)
        {
            ClipOptions options = file.ToOptions(settings);
            ClipCompressionMeasure measure = ClipCompressionMeasure.Measure(raw, options);
            _measures[preset] = measure;
            float ratio = sourceSize / (float)Math.Max(measure.Size, 1);
            string error = $"{FormatMillimetres(measure.LargestError)} at {measure.LargestJoint}";
            int users = CountClips(clips, preset, presets);
            rows.Add(new ClipPresetRow(name, preset, FormatKilobytes(measure.Size), string.Create(CultureInfo.InvariantCulture, $"{ratio:0.0} ×"), error, measure.LargestError > Allowed, users));
        }

        string? chosen = Selected?.Preset;
        string own = ResolvePreset(_clip.Path, file, presets);
        Rows = rows;
        Selected = rows.FirstOrDefault(row => row.Preset == chosen && !row.IsSource) ?? rows.FirstOrDefault(row => row.Preset == own);
        Compare.Refresh();
    }

    /// <summary>The clip compressed with the preset and measured, or null for the source or a preset not measured.</summary>
    internal ClipCompressionMeasure? FindMeasure(string preset) => _measures.GetValueOrDefault(preset);

    /// <summary>The error in millimetres, as the dock shows it: "0.8 mm".</summary>
    public static string FormatMillimetres(float metres) => string.Create(CultureInfo.InvariantCulture, $"{metres * 1000:0.0} mm");

    partial void OnSelectedChanged(ClipPresetRow? value)
    {
        ShowPreset(value);
        if (value is null || !_measures.TryGetValue(value.Preset, out ClipCompressionMeasure? measure))
        {
            Joints = [];
            Largest = [];
            LargestText = "";
            SizeText = "";
            ErrorText = "";
            KeysText = "";
            StillText = "";
            return;
        }

        ShowFigures(measure);

        List<ClipJointError> joints = [];
        float[] largest = [];
        foreach ((string joint, float[] errors) in measure.JointErrors)
        {
            if (largest.Length == 0)
            {
                largest = new float[errors.Length];
            }

            float most = 0;
            for (int frame = 0; frame < errors.Length; frame++)
            {
                most = MathF.Max(most, errors[frame]);
                largest[frame] = MathF.Max(largest[frame], errors[frame]);
            }

            joints.Add(new ClipJointError(joint, most, errors));
        }

        joints.Sort(static (first, second) => second.Largest.CompareTo(first.Largest));
        Joints = [.. joints.Take(ShownJoints)];
        Largest = largest;
        LargestText = FormatMillimetres(measure.LargestError);
    }

    /// <summary>Opens the chosen preset's tab, keeping the one open when the same preset is chosen again after a measure.</summary>
    private void ShowPreset(ClipPresetRow? row)
    {
        if (row is not null && Preset is { } open && (open.Path.Length > 0 ? open.Path : open.Name) == row.Preset)
        {
            return;
        }

        if (Preset is { } old)
        {
            old.Changed -= RefreshPreset;
        }

        Preset = MakePreset(row);
        if (Preset is { } made)
        {
            made.Changed += RefreshPreset;
        }
    }

    private CompressionPresetViewModel? MakePreset(ClipPresetRow? row)
    {
        if (row is null || row.IsSource)
        {
            return null;
        }

        if (CompressionSettings.FindPreset(row.Preset) is { } engine)
        {
            return CompressionPresetViewModel.ForEngine(engine);
        }

        try
        {
            return new CompressionPresetViewModel(_content, row.Preset, FindMasks());
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private void ShowFigures(ClipCompressionMeasure measure)
    {
        Clip clip = measure.Clip;
        int sourceFrames = measure.JointErrors.Values.FirstOrDefault()?.Length ?? clip.FrameCount;
        int moving = clip.Kinds.Count(static kind => kind == TrackKind.Animated);
        int still = 0;
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            bool moves = clip.GetKind(joint, TrackPart.Rotation) == TrackKind.Animated
                || clip.GetKind(joint, TrackPart.Translation) == TrackKind.Animated
                || clip.GetKind(joint, TrackPart.Scale) == TrackKind.Animated;
            if (!moves)
            {
                still++;
            }
        }

        SizeText = $"{FormatKilobytes(measure.Size)} of {FormatKilobytes(measure.SourceSize)}";
        ErrorText = string.Create(CultureInfo.InvariantCulture, $"{FormatMillimetres(measure.LargestError)} at {measure.LargestJoint}, {measure.LargestTime:0.00} s");
        KeysText = string.Create(CultureInfo.InvariantCulture, $"{moving * clip.FrameCount:N0} of {clip.Kinds.Length * sourceFrames:N0}");
        StillText = string.Create(CultureInfo.InvariantCulture, $"{still} of {clip.Joints.Length} joints");
    }

    /// <summary>The masks the project's skeletons name, which a preset's Add mask offers.</summary>
    private List<string> FindMasks()
    {
        SortedSet<string> masks = new(StringComparer.Ordinal);
        foreach (string path in FindFiles(SkeletonFile.Extension))
        {
            if (Read(path, AnimationJsonContext.Default.SkeletonFile) is { } skeleton)
            {
                masks.UnionWith(skeleton.Masks.Keys);
            }
        }

        return [.. masks];
    }

    /// <summary>Gives the clip the chosen preset.</summary>
    [RelayCommand]
    private void Use()
    {
        if (Selected is not { IsSource: false } row)
        {
            return;
        }

        _clip.Compression = row.Preset;
        Refresh();
    }

    /// <summary>Writes a new preset file of the default tolerance beside the clip, named Preset (then Preset 2 and on), and chooses it.</summary>
    [RelayCommand]
    private void AddPreset()
    {
        string clipPath = _clip.Path;
        int slash = clipPath.LastIndexOf('/');
        string folder = slash < 0 ? "" : clipPath[..(slash + 1)];
        string path = folder + "Preset" + CompressionPresetFile.Extension;
        for (int number = 2; File.Exists(_content.GetFullPath(path)); number++)
        {
            path = string.Create(CultureInfo.InvariantCulture, $"{folder}Preset {number}{CompressionPresetFile.Extension}");
        }

        int depth = folder.Count(static character => character == '/');
        IEnumerable<string> ups = Enumerable.Repeat("../", depth);
        string up = string.Concat(ups);
        CompressionPresetFile preset = new() { Schema = $"{up}.schemas/compression.schema.json" };
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, WriterOptions))
        {
            JsonSerializer.Serialize(writer, preset, AnimationJsonContext.Default.CompressionPresetFile);
        }

        byte[] bytes = stream.ToArray();
        _content.Write(path, bytes);
        Refresh();
        Selected = Rows.FirstOrDefault(row => row.Preset == path);
    }

    /// <summary>The engine's presets, then the project's preset files by path, each with its settings.</summary>
    private List<(string Name, string Preset, CompressionSettings Settings, CompressionPresetFile? File)> FindPresets()
    {
        List<(string, string, CompressionSettings, CompressionPresetFile?)> presets = [];
        foreach (CompressionSettings preset in EnginePresets)
        {
            presets.Add((preset.Name, preset.Name, preset, null));
        }

        foreach (string path in FindFiles(CompressionPresetFile.Extension))
        {
            CompressionPresetFile? file = Read(path, AnimationJsonContext.Default.CompressionPresetFile);
            if (file is null)
            {
                continue;
            }

            string name = Path.GetFileNameWithoutExtension(path);
            CompressionSettings settings = file.ToSettings(name, _maskJoints);
            presets.Add((name, path, settings, file));
        }

        return presets;
    }

    private List<(string Path, ClipFile File)> ReadClips()
    {
        List<(string, ClipFile)> clips = [];
        foreach (string path in FindFiles(ClipFile.Extension))
        {
            if (Read(path, AnimationJsonContext.Default.ClipFile) is { } clip)
            {
                clips.Add((path, clip));
            }
        }

        return clips;
    }

    /// <summary>The clips the preset compresses, as the builder picks: those naming it, and those naming none it is the first to apply to.</summary>
    private static int CountClips(List<(string Path, ClipFile File)> clips, string preset, List<(string Name, string Preset, CompressionSettings Settings, CompressionPresetFile? File)> presets)
    {
        int count = 0;
        foreach ((string path, ClipFile clip) in clips)
        {
            string used = ResolvePreset(path, clip, presets);
            if (string.Equals(used, preset, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The preset the builder compresses the clip with: the one it names, else the first preset file by path that applies to it, else Body.</summary>
    private static string ResolvePreset(string path, ClipFile clip, List<(string Name, string Preset, CompressionSettings Settings, CompressionPresetFile? File)> presets)
    {
        if (clip.Compression.Length > 0)
        {
            return clip.Compression;
        }

        foreach ((_, string preset, _, CompressionPresetFile? file) in presets)
        {
            if (file is not null && file.AppliesToClip(path, clip.Tags))
            {
                return preset;
            }
        }

        return CompressionSettings.Body.Name;
    }

    /// <summary>What of the clip's file its compression depends on, so an edit of anything else does not measure every preset again.</summary>
    private static string DescribeCompression(ClipFile file)
    {
        string joints = string.Join(",", file.Joints.Select(static joint => $"{joint.Key}={joint.Value}"));
        string tags = string.Join(",", file.Tags);
        return $"{file.Source}|{file.Compression}|{file.RootMotion}|{file.Loop}|{file.Speed}|{joints}|{tags}";
    }

    private void OnClipChanged()
    {
        string described = DescribeCompression(_clip.Document.File);
        if (described != _measured)
        {
            Refresh();
        }
    }

    /// <summary>Measures the edited preset alone again, from the source read before, keeping the others' measures.</summary>
    private void RefreshPreset()
    {
        if (_raw is not { } raw || Preset is not { } open || Rows.Count == 0)
        {
            Refresh();
            return;
        }

        string key = open.Path.Length > 0 ? open.Path : open.Name;
        List<(string Name, string Preset, CompressionSettings Settings, CompressionPresetFile? File)> presets = FindPresets();
        int found = presets.FindIndex(preset => preset.Preset == key);
        int row = Rows.ToList().FindIndex(each => each.Preset == key);
        if (found < 0 || row < 0)
        {
            Refresh();
            return;
        }

        (string name, string presetKey, CompressionSettings settings, _) = presets[found];
        ClipOptions options = _clip.Document.File.ToOptions(settings);
        ClipCompressionMeasure measure = ClipCompressionMeasure.Measure(raw, options);
        _measures[presetKey] = measure;
        int sourceSize = raw.FrameCount * raw.Joints.Length * ClipCompressionMeasure.SourceJointBytes;
        float ratio = sourceSize / (float)Math.Max(measure.Size, 1);
        string error = $"{FormatMillimetres(measure.LargestError)} at {measure.LargestJoint}";
        ClipPresetRow updated = Rows[row] with
        {
            Name = name,
            Size = FormatKilobytes(measure.Size),
            Ratio = string.Create(CultureInfo.InvariantCulture, $"{ratio:0.0} ×"),
            Error = error,
            IsOver = measure.LargestError > Allowed,
        };
        List<ClipPresetRow> rows = [.. Rows];
        rows[row] = updated;
        Rows = rows;
        Selected = updated;
        Compare.Refresh();
    }

    private List<string> FindFiles(string extension) => FindFiles(_content, extension);

    /// <summary>The paths of the content's files of the extension, in order.</summary>
    internal static List<string> FindFiles(UnsavedContent content, string extension)
    {
        string root = content.GetFullPath("");
        if (!Directory.Exists(root))
        {
            return [];
        }

        string[] files = Directory.GetFiles(root, "*" + extension, SearchOption.AllDirectories);
        List<string> paths = [.. files.Select(file => Path.GetRelativePath(root, file).Replace('\\', '/'))];
        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    private T? Read<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            byte[] bytes = _content.Read(path);
            return JsonSerializer.Deserialize(bytes, type);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            return null;
        }
    }

    private static string FormatKilobytes(int bytes)
    {
        float kilobytes = bytes / 1024f;
        if (kilobytes < 100)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kilobytes:0.0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{kilobytes:0} KB");
    }
}
