using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Compression;
using FlickerVoid.Engine.Animation.Serialization;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>
/// The Clip tab over a clip file (the animation mockups' boards 1 and 5): its source and playback, tags, compression, events,
/// curves with their keys, and warp windows. Scalars are written as single values; a list is written whole.
/// </summary>
public sealed partial class ClipToolViewModel : ObservableObject
{
    private bool _showing;

    public ClipToolViewModel(UnsavedContent content, string path)
    {
        Document = new ClipDocument(content, path);
        Presets = FindPresets(content);
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        Document.Changed += Refresh;
        Refresh();
    }

    public ClipDocument Document { get; }

    public string Name { get; }

    public string Path => Document.Path;

    /// <summary>The engine's presets, then the project's preset files by path, as the clip may name them.</summary>
    public IReadOnlyList<string> Presets { get; }

    public string Model => Document.File.SplitSource().Model;

    public string Take => Document.File.SplitSource().Take ?? "";

    /// <summary>The length and frames of the built clip, as the tab's heading shows them: "1.80 s · 54 frames".</summary>
    public string Length => Document.Built is { } built ? $"{FormatSeconds(built.Duration)} · {built.FrameCount} frames" : "";

    public string Rate => Document.Built is { } built ? $"{built.FrameRate.ToString("0.##", CultureInfo.InvariantCulture)} fps" : "";

    public bool Loop
    {
        get => Document.File.Loop;
        set => SetValue(value, value == Loop, "loop");
    }

    public bool IsMover => Document.File.RootMotion == RootMotionMode.Mover;

    public bool IsAnimation => Document.File.RootMotion == RootMotionMode.Animation;

    public bool IsNone => Document.File.RootMotion == RootMotionMode.None;

    /// <summary>How far the root goes and turns over the built clip: "0.31 m · 12°".</summary>
    public string Travels
    {
        get
        {
            if (Document.Built is not { } built)
            {
                return "";
            }

            float metres = built.Speed * built.Duration;
            float degrees = float.RadiansToDegrees(built.TurnRate * built.Duration);
            return string.Create(CultureInfo.InvariantCulture, $"{metres:0.00} m · {degrees:0}°");
        }
    }

    public IReadOnlyList<string> Tags => Document.File.Tags;

    public string Compression
    {
        get => Document.File.Compression;
        set => SetValue(value, value == Compression, "compression");
    }

    /// <summary>The built clip's size beside its frames uncompressed: "5.9 KB of 92 KB".</summary>
    public string Size
    {
        get
        {
            if (Document.Built is not { } built)
            {
                return "";
            }

            int raw = built.FrameCount * built.Joints.Length * 10 * sizeof(float);
            return $"{FormatKilobytes(built.Size)} of {FormatKilobytes(raw)}";
        }
    }

    public ObservableCollection<ClipJointOverrideRow> JointOverrides { get; } = [];

    /// <summary>Where a new event or key goes: the playback dock's time.</summary>
    public float NewTime { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ClipEventRow> Events { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEvent), nameof(EventName), nameof(EventTime), nameof(EventFrame))]
    public partial ClipEventRow? SelectedEvent { get; set; }

    public bool HasEvent => Event is not null;

    public string EventName
    {
        get => Event?.Name ?? "";
        set => EditEvent(found => found.Name = value, value == EventName);
    }

    public float EventTime
    {
        get => Event?.Time ?? 0;
        set
        {
            float time = ClampTime(value);
            EditEvent(found => found.Time = time, time == EventTime);
        }
    }

    /// <summary>The frame of the built clip the event falls on: "31 of 54".</summary>
    public string EventFrame
    {
        get
        {
            if (Event is not { } found || Document.Built is not { } built)
            {
                return "";
            }

            int frame = (int)MathF.Round(found.Time * built.FrameRate);
            return $"{frame} of {built.FrameCount}";
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<ClipListRow> Curves { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCurve), nameof(KeyHeading), nameof(HasKey), nameof(KeyTime), nameof(KeyValue), nameof(IsLinear), nameof(IsSmooth), nameof(IsStep))]
    public partial ClipListRow? SelectedCurve { get; set; }

    /// <summary>The chosen key of the chosen curve, by its place in time; -1 for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeyHeading), nameof(HasKey), nameof(KeyTime), nameof(KeyValue), nameof(IsLinear), nameof(IsSmooth), nameof(IsStep))]
    public partial int SelectedKey { get; set; } = -1;

    public bool HasCurve => Keys is not null;

    public bool HasKey => Key is not null;

    public string KeyHeading => Keys is { } keys && Key is not null ? $"Key {SelectedKey + 1} of {keys.Count}" : "";

    public float KeyTime
    {
        get => Key?.Time ?? 0;
        set
        {
            float time = ClampTime(value);
            EditKey(found => found.Time = time, time == KeyTime);
        }
    }

    public float KeyValue
    {
        get => Key?.Value ?? 0;
        set => EditKey(found => found.Value = value, value == KeyValue);
    }

    public bool IsLinear => Key?.Shape == KeyShape.Linear;

    public bool IsSmooth => Key?.Shape == KeyShape.Smooth;

    public bool IsStep => Key?.Shape == KeyShape.Step;

    [ObservableProperty]
    public partial IReadOnlyList<ClipListRow> Warps { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarp), nameof(WarpJoint), nameof(WarpTarget), nameof(WarpFrom), nameof(WarpTo), nameof(IsPosition), nameof(IsBoth), nameof(IsRotation))]
    public partial ClipListRow? SelectedWarp { get; set; }

    public bool HasWarp => Warp is not null;

    public string WarpJoint
    {
        get => Warp?.Joint ?? "";
        set => EditWarp(found => found.Joint = value, value == WarpJoint);
    }

    public string WarpTarget
    {
        get => Warp?.Target ?? "";
        set => EditWarp(found => found.Target = value, value == WarpTarget);
    }

    public float WarpFrom
    {
        get => Warp?.From ?? 0;
        set => SetWarp(value, MathF.Max(value, WarpTo));
    }

    public float WarpTo
    {
        get => Warp?.To ?? 0;
        set => SetWarp(MathF.Min(WarpFrom, value), value);
    }

    public bool IsPosition => Warp?.Warps == WarpChannels.Position;

    public bool IsBoth => Warp?.Warps == WarpChannels.Both;

    public bool IsRotation => Warp?.Warps == WarpChannels.Rotation;

    private ClipFileEvent? Event => SelectedEvent is { } row && row.Index < Document.File.Events.Count ? Document.File.Events[row.Index] : null;

    private List<ClipFileKey>? Keys => SelectedCurve is { } row ? Document.File.Curves.GetValueOrDefault(row.Name) : null;

    private ClipFileKey? Key => Keys is { } keys && SelectedKey >= 0 && SelectedKey < keys.Count ? keys[SelectedKey] : null;

    private ClipFileWarp? Warp => SelectedWarp is { } row && row.Index < Document.File.Warps.Count ? Document.File.Warps[row.Index] : null;

    /// <summary>Shows the file as it is now, keeping what is chosen where it still is.</summary>
    private static List<string> FindPresets(UnsavedContent content)
    {
        List<string> presets = [CompressionSettings.Body.Name, CompressionSettings.Fine.Name, CompressionSettings.Crowd.Name];
        string root = content.GetFullPath("");
        if (!Directory.Exists(root))
        {
            return presets;
        }

        string[] files = Directory.GetFiles(root, "*" + CompressionPresetFile.Extension, SearchOption.AllDirectories);
        List<string> paths = [.. files.Select(file => System.IO.Path.GetRelativePath(root, file).Replace('\\', '/'))];
        paths.Sort(StringComparer.Ordinal);
        presets.AddRange(paths);
        return presets;
    }

    public void Refresh()
    {
        ClipFile file = Document.File;
        int eventIndex = SelectedEvent?.Index ?? -1;
        string? curve = SelectedCurve?.Name;
        int key = SelectedKey;
        int warp = SelectedWarp?.Index ?? -1;

        List<ClipEventRow> events = [];
        for (int index = 0; index < file.Events.Count; index++)
        {
            ClipFileEvent found = file.Events[index];
            events.Add(new ClipEventRow(index, found.Name, found.Time, FormatSeconds(found.Time)));
        }

        events.Sort(static (first, second) => first.Time.CompareTo(second.Time));
        List<ClipListRow> curves = [];
        foreach ((string name, List<ClipFileKey> keys) in file.Curves)
        {
            curves.Add(new ClipListRow(curves.Count, name, DescribeRange(keys)));
        }

        List<ClipListRow> warps = [];
        for (int index = 0; index < file.Warps.Count; index++)
        {
            ClipFileWarp found = file.Warps[index];
            string span = string.Create(CultureInfo.InvariantCulture, $"{found.From:0.00} to {found.To:0.00} s");
            warps.Add(new ClipListRow(index, $"{found.Joint} to {found.Target}", span));
        }

        Events = events;
        Curves = curves;
        Warps = warps;
        SelectedEvent = events.FirstOrDefault(row => row.Index == eventIndex);
        SelectedCurve = curves.FirstOrDefault(row => row.Name == curve);
        SelectedKey = key;
        SelectedWarp = warps.FirstOrDefault(row => row.Index == warp);
        _showing = true;
        JointOverrides.Clear();
        foreach ((string joint, float multiplier) in file.Joints)
        {
            JointOverrides.Add(new ClipJointOverrideRow(joint, multiplier, WriteJointOverride));
        }

        _showing = false;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Tags the clip; a tag it has already is left.</summary>
    public void AddTag(string tag)
    {
        if (tag.Length == 0 || Tags.Contains(tag))
        {
            return;
        }

        List<string> tags = [.. Tags, tag];
        WriteList(tags, AnimationJsonContext.Default.ListString, "tags");
    }

    /// <summary>Gives the clip these tags in place of its own, as the tag picker picks them.</summary>
    public void SetTags(IReadOnlyList<string> tags)
    {
        List<string> list = [.. tags];
        WriteList(list, AnimationJsonContext.Default.ListString, "tags");
    }

    /// <summary>Gives the joint a tolerance of its own, at the preset's to begin with.</summary>
    public void AddJointOverride(string joint)
    {
        if (Document.File.Joints.ContainsKey(joint))
        {
            return;
        }

        Document.Edit(json => CharacterJson.Set(json, 1f, "joints", joint));
    }

    /// <summary>Adds a key to the chosen curve and chooses it.</summary>
    public void AddKey(float time, float value)
    {
        if (SelectedCurve is not { } row || Keys is not { } keys)
        {
            return;
        }

        ClipFileKey added = new() { Time = time, Value = value };
        List<ClipFileKey> edited = [.. keys, added];
        edited.Sort(static (first, second) => first.Time.CompareTo(second.Time));
        int chosen = edited.IndexOf(added);
        WriteCurve(row.Name, edited);
        SelectedKey = chosen;
    }

    /// <summary>Renames the chosen curve when the name is free.</summary>
    public void RenameCurve(string name)
    {
        if (SelectedCurve is not { } row || name.Length == 0 || Document.File.Curves.ContainsKey(name))
        {
            return;
        }

        Document.Edit(json =>
        {
            if (json["curves"] is not JsonObject curves || curves[row.Name] is not { } keys)
            {
                return;
            }

            curves.Remove(row.Name);
            curves[name] = keys;
        });
        SelectedCurve = Curves.FirstOrDefault(found => found.Name == name);
    }

    partial void OnSelectedCurveChanged(ClipListRow? value) => SelectedKey = value is null ? -1 : 0;

    [RelayCommand]
    private void RemoveTag(string tag)
    {
        List<string> tags = [.. Tags];
        if (tags.Remove(tag))
        {
            WriteList(tags, AnimationJsonContext.Default.ListString, "tags");
        }
    }

    [RelayCommand]
    private void ChooseRootMotion(RootMotionMode mode) => SetValue(mode.ToString(), mode == Document.File.RootMotion, "rootMotion");

    [RelayCommand]
    private void RemoveJointOverride(string joint)
    {
        Document.Edit(json =>
        {
            if (json["joints"] is JsonObject joints)
            {
                joints.Remove(joint);
            }
        });
    }

    [RelayCommand]
    private void AddEvent()
    {
        ClipFileEvent added = new() { Name = "Event", Time = NewTime };
        List<ClipFileEvent> events = [.. Document.File.Events, added];
        WriteEvents(events, added);
    }

    [RelayCommand]
    private void RemoveEvent()
    {
        if (Event is not { } found)
        {
            return;
        }

        List<ClipFileEvent> events = [.. Document.File.Events];
        events.Remove(found);
        SelectedEvent = null;
        WriteEvents(events, null);
    }

    [RelayCommand]
    private void AddCurve()
    {
        string name = CharacterJson.FindFreeName("Curve", Document.File.Curves.ContainsKey);
        List<ClipFileKey> keys = [new ClipFileKey()];
        WriteCurve(name, keys);
        SelectedCurve = Curves.FirstOrDefault(row => row.Name == name);
        SelectedKey = 0;
    }

    [RelayCommand]
    private void RemoveCurve()
    {
        if (SelectedCurve is not { } row)
        {
            return;
        }

        SelectedCurve = null;
        Document.Edit(json =>
        {
            if (json["curves"] is JsonObject curves)
            {
                curves.Remove(row.Name);
            }
        });
    }

    [RelayCommand]
    private void RemoveKey()
    {
        if (SelectedCurve is not { } row || Keys is not { } keys || Key is not { } found)
        {
            return;
        }

        List<ClipFileKey> edited = [.. keys];
        edited.Remove(found);
        int chosen = Math.Min(SelectedKey, edited.Count - 1);
        WriteCurve(row.Name, edited);
        SelectedKey = chosen;
    }

    [RelayCommand]
    private void ChooseShape(KeyShape shape) => EditKey(found => found.Shape = shape, Key?.Shape == shape);

    [RelayCommand]
    private void AddWarp()
    {
        ClipFileWarp added = new();
        List<ClipFileWarp> warps = [.. Document.File.Warps, added];
        WriteList(warps, AnimationJsonContext.Default.ListClipFileWarp, "warps");
        SelectedWarp = Warps.FirstOrDefault(row => row.Index == warps.Count - 1);
    }

    [RelayCommand]
    private void RemoveWarp()
    {
        if (Warp is not { } found)
        {
            return;
        }

        List<ClipFileWarp> warps = [.. Document.File.Warps];
        warps.Remove(found);
        SelectedWarp = null;
        WriteList(warps, AnimationJsonContext.Default.ListClipFileWarp, "warps");
    }

    [RelayCommand]
    private void ChooseWarps(WarpChannels warps) => EditWarp(found => found.Warps = warps, Warp?.Warps == warps);

    /// <summary>While set, edits keep the events' and keys' order, so a drag's items keep their places; <see cref="SortHeld"/> sorts them after.</summary>
    public bool HoldsOrder { get; set; }

    /// <summary>Moves the chosen warp window, kept within the clip and its start before its end.</summary>
    public void SetWarp(float from, float to)
    {
        float start = ClampTime(from);
        float end = MathF.Max(start, ClampTime(to));
        EditWarp(found =>
        {
            found.From = start;
            found.To = end;
        }, start == WarpFrom && end == WarpTo);
    }

    /// <summary>Writes the events and every curve's keys in time order where an edit held them out of it.</summary>
    public void SortHeld()
    {
        ClipFile file = Document.File;
        if (!IsInOrder(file.Events.Select(static found => found.Time)))
        {
            ClipFileEvent? chosen = Event;
            WriteEvents([.. file.Events], chosen);
        }

        ClipFileKey? chosenKey = Key;
        string? chosenCurve = SelectedCurve?.Name;
        List<(string Name, List<ClipFileKey> Keys)> curves = [.. Document.File.Curves.Select(static curve => (curve.Key, curve.Value))];
        foreach ((string name, List<ClipFileKey> keys) in curves)
        {
            if (IsInOrder(keys.Select(static key => key.Time)))
            {
                continue;
            }

            List<ClipFileKey> sorted = [.. keys];
            sorted.Sort(static (first, second) => first.Time.CompareTo(second.Time));
            WriteCurve(name, sorted);
            if (name == chosenCurve && chosenKey is not null)
            {
                SelectedKey = sorted.IndexOf(chosenKey);
            }
        }
    }

    private static bool IsInOrder(IEnumerable<float> times)
    {
        float last = float.NegativeInfinity;
        foreach (float time in times)
        {
            if (time < last)
            {
                return false;
            }

            last = time;
        }

        return true;
    }

    /// <summary>A time within the built clip, or not before its start while it isn't built.</summary>
    private float ClampTime(float time)
    {
        float end = Document.Built?.Duration ?? float.MaxValue;
        return Math.Clamp(time, 0, end);
    }

    private void EditEvent(Action<ClipFileEvent> change, bool same)
    {
        if (same || Event is not { } found)
        {
            return;
        }

        change(found);
        List<ClipFileEvent> events = [.. Document.File.Events];
        WriteEvents(events, found);
    }

    /// <summary>Writes the events in time order and chooses the one given.</summary>
    private void WriteEvents(List<ClipFileEvent> events, ClipFileEvent? chosen)
    {
        if (!HoldsOrder)
        {
            events.Sort(static (first, second) => first.Time.CompareTo(second.Time));
        }

        int index = chosen is null ? -1 : events.IndexOf(chosen);
        WriteList(events, AnimationJsonContext.Default.ListClipFileEvent, "events");
        SelectedEvent = Events.FirstOrDefault(row => row.Index == index);
    }

    private void EditKey(Action<ClipFileKey> change, bool same)
    {
        if (same || SelectedCurve is not { } row || Keys is not { } keys || Key is not { } found)
        {
            return;
        }

        change(found);
        List<ClipFileKey> edited = [.. keys];
        if (!HoldsOrder)
        {
            edited.Sort(static (first, second) => first.Time.CompareTo(second.Time));
        }

        int chosen = edited.IndexOf(found);
        WriteCurve(row.Name, edited);
        SelectedKey = chosen;
    }

    private void EditWarp(Action<ClipFileWarp> change, bool same)
    {
        if (same || Warp is not { } found)
        {
            return;
        }

        change(found);
        List<ClipFileWarp> warps = [.. Document.File.Warps];
        WriteList(warps, AnimationJsonContext.Default.ListClipFileWarp, "warps");
    }

    private void WriteCurve(string name, List<ClipFileKey> keys)
    {
        JsonNode? node = JsonSerializer.SerializeToNode(keys, AnimationJsonContext.Default.ListClipFileKey);
        Document.Edit(json => CharacterJson.Set(json, node, "curves", name));
    }

    private void WriteList<T>(List<T> list, System.Text.Json.Serialization.Metadata.JsonTypeInfo<List<T>> typeInfo, string property)
    {
        JsonNode? node = JsonSerializer.SerializeToNode(list, typeInfo);
        Document.Edit(json => json[property] = node);
    }

    private void WriteJointOverride(ClipJointOverrideRow row)
    {
        if (_showing)
        {
            return;
        }

        Document.Edit(json => CharacterJson.Set(json, row.Multiplier, "joints", row.Joint));
    }

    private void SetValue(JsonNode? value, bool same, string property)
    {
        if (same)
        {
            return;
        }

        Document.Edit(json => json[property] = value);
    }

    private static string DescribeRange(List<ClipFileKey> keys)
    {
        if (keys.Count == 0)
        {
            return "";
        }

        float lowest = keys.Min(static key => key.Value);
        float highest = keys.Max(static key => key.Value);
        return string.Create(CultureInfo.InvariantCulture, $"{lowest:0.00} to {highest:0.00}");
    }

    private static string FormatSeconds(float seconds) => string.Create(CultureInfo.InvariantCulture, $"{seconds:0.00} s");

    private static string FormatKilobytes(int bytes)
    {
        float kilobytes = bytes / 1024f;
        if (kilobytes < 10)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kilobytes:0.0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{kilobytes:0} KB");
    }
}
