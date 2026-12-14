using System.Globalization;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups.Live;

/// <summary>
/// The setup editor's live debugging (boards 10 to 13): a character of the level playing the setup, played on each tick while live,
/// its state, variation, blending transition and parameters lit on the views, what the dock sets held on it, its pose for the
/// preview, and the last seconds recorded for the replay, which scrubs back through them with the character paused.
/// </summary>
public sealed partial class SetupLiveViewModel : ObservableObject
{
    private readonly string _setup;
    private readonly SetupStatesViewModel _states;
    private readonly SetupParametersViewModel _parameters;
    private readonly ILiveCharacters? _characters;
    private readonly Action<string> _status;
    private readonly Dictionary<string, LiveMachine> _machines = new(StringComparer.Ordinal);
    private string _shownStatus = "";
    private float _time;
    private string _previewTitle = "";
    private string _previewPlayed = "";
    private string _previewSkeleton = "";
    private float _previewTime;

    public SetupLiveViewModel(string setup, SetupStatesViewModel states, SetupParametersViewModel parameters, ILiveCharacters? characters, Action<string> status)
    {
        _setup = setup;
        _states = states;
        _parameters = parameters;
        _characters = characters;
        _status = status;
        parameters.Mocked += HandleMocked;
        parameters.Freed += HandleFreed;
        parameters.TagsMocked += HandleTagsMocked;
        Refresh();
    }

    /// <summary>The level's characters playing the setup.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoLive))]
    public partial IReadOnlyList<LiveCharacter> Characters { get; private set; } = [];

    /// <summary>The character shown live.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewTitle))]
    public partial LiveCharacter? Character { get; set; }

    public bool CanGoLive => Characters.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewTitle), nameof(ShowsPose))]
    public partial bool IsLive { get; set; }

    /// <summary>Whether the character is held where it is, neither played nor recorded.</summary>
    [ObservableProperty]
    public partial bool IsPaused { get; set; }

    /// <summary>The pose the preview draws: the character's now, or the replay's frame.</summary>
    [ObservableProperty]
    public partial LivePose? Pose { get; private set; }

    /// <summary>What the pose preview shows: the live character, else the file previewed.</summary>
    public string PreviewTitle => IsLive ? Character?.Name ?? "" : _previewTitle;

    /// <summary>Whether the pose preview shows: while live, or while a file is previewed.</summary>
    public bool ShowsPose => IsLive || _previewPlayed.Length > 0;

    public SetupReplay Replay { get; } = new();

    /// <summary>The seconds the replay keeps.</summary>
    public float Keeps
    {
        get => Replay.Keeps;
        set
        {
            if (Replay.Keeps != value)
            {
                Replay.Keeps = value;
                OnPropertyChanged();
            }
        }
    }

    public IReadOnlyList<float> KeepChoices { get; } = [5, 10, 30];

    [ObservableProperty]
    public partial bool IsReplayOpen { get; set; }

    /// <summary>How far before the newest frame the replay shows, in seconds: 0 is now, -3.2 is 3.2 seconds before.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReplayText), nameof(FrameText))]
    public partial float ReplayAgo { get; set; }

    /// <summary>Whether the replay plays its frames on toward now.</summary>
    [ObservableProperty]
    public partial bool IsReplayPlaying { get; set; }

    public string ReplayText => $"{ReplayAgo.ToString("0.00", CultureInfo.InvariantCulture)} s";

    public string FrameText
    {
        get
        {
            int index = FindReplayIndex();
            return index < 0 ? "" : $"frame {index + 1} of {Replay.Frames.Count}";
        }
    }

    /// <summary>The frame the views show: the replay's while it is scrubbed back, else the newest.</summary>
    public LiveFrame? Shown { get; private set; }

    /// <summary>Whether the frames read carry the pose graph's node reports, as the Pose graph view shows them.</summary>
    [ObservableProperty]
    public partial bool InspectsGraph { get; set; }

    /// <summary>The pose graph node whose pose the frames carry, as the Pose graph view pins it on a wire; null for none.</summary>
    [ObservableProperty]
    public partial string? WatchedNode { get; set; }

    /// <summary>What the status line tells of a frame after the character's name, in place of the machine's state; null for that.</summary>
    public Func<LiveFrame, string>? Describe { get; set; }

    /// <summary>Raised after each recorded frame and each scrub, for the replay's lanes.</summary>
    public event Action? Recorded;

    /// <summary>Finds the level's characters playing the setup again, keeping the one shown where it still plays it.</summary>
    public void Refresh()
    {
        IReadOnlyList<LiveCharacter> found = _characters?.Find(_setup) ?? [];
        Characters = found;
        LiveCharacter? kept = found.FirstOrDefault(candidate => candidate.Entity == Character?.Entity);
        Character = kept ?? found.FirstOrDefault();
        if (Character is null && IsLive)
        {
            IsLive = false;
        }
    }

    /// <summary>
    /// One frame of the editor: while live and not paused, plays the level on, reads and records the character and shows it; a
    /// replay playing on steps toward now and lets the character go on once it gets there.
    /// </summary>
    public void Tick(float seconds)
    {
        if (!IsLive && _previewPlayed.Length > 0)
        {
            _previewTime += seconds;
            ShowPreview();
            return;
        }

        if (!IsLive || _characters is null || Character is not { } character)
        {
            return;
        }

        if (IsReplayPlaying)
        {
            ReplayAgo = Math.Min(ReplayAgo + seconds, 0);
            if (ReplayAgo >= 0)
            {
                IsReplayPlaying = false;
                IsPaused = false;
            }

            return;
        }

        if (IsPaused)
        {
            return;
        }

        _characters.Play(seconds);
        _time += seconds;
        if (_characters.Read(character, _time) is not { } read)
        {
            return;
        }

        LiveFrame frame = Follow(read);
        Replay.Add(frame);
        Show(frame);
        OnPropertyChanged(nameof(FrameText));
        Recorded?.Invoke();
    }

    /// <summary>
    /// Shows a played file's pose in the preview while not live, looping from its start, as the Motion map's selected entry plays;
    /// an empty file shows none.
    /// </summary>
    public void PreviewPlayed(string title, string played, string skeleton)
    {
        _previewTitle = title;
        _previewPlayed = played;
        _previewSkeleton = skeleton;
        _previewTime = 0;
        OnPropertyChanged(nameof(PreviewTitle));
        OnPropertyChanged(nameof(ShowsPose));
        if (!IsLive)
        {
            ShowPreview();
        }
    }

    [RelayCommand]
    public void StepBack() => StepTo(FindReplayIndex() - 1);

    [RelayCommand]
    public void StepForward() => StepTo(FindReplayIndex() + 1);

    [RelayCommand]
    public void ToStart() => StepTo(0);

    [RelayCommand]
    public void ToEnd() => StepTo(Replay.Frames.Count - 1);

    /// <summary>Plays the replay on from where it is, or holds it.</summary>
    [RelayCommand]
    public void PlayReplay()
    {
        IsReplayPlaying = !IsReplayPlaying;
        if (IsReplayPlaying)
        {
            IsPaused = true;
        }
    }

    [RelayCommand]
    public void TogglePause() => IsPaused = !IsPaused;

    /// <summary>
    /// Writes the kept frames into a JSON file in <paramref name="folder"/>, named after the setup, the character and the time, and
    /// returns its path: each frame's time, machines (state, variation, seconds in the state, blending), parameters and tags.
    /// </summary>
    public string SaveReplay(string folder, DateTime now)
    {
        Directory.CreateDirectory(folder);
        string setup = System.IO.Path.GetFileNameWithoutExtension(_setup);
        string who = Character?.Name ?? "";
        string stamp = now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture);
        string path = System.IO.Path.Combine(folder, $"{setup} {who} {stamp}.json");
        using FileStream stream = File.Create(path);
        using Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("setup", _setup);
        writer.WriteString("character", who);
        writer.WriteStartArray("frames");
        foreach (LiveFrame frame in Replay.Frames)
        {
            WriteFrame(writer, frame);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        return path;
    }

    [RelayCommand]
    public void ToggleReplay() => IsReplayOpen = !IsReplayOpen;

    /// <summary>Lights the frame shown again, as the views' choices change what it tells.</summary>
    public void ShowAgain()
    {
        if (Shown is { } frame)
        {
            Show(frame);
        }
    }

    partial void OnInspectsGraphChanged(bool value) => Inspect();

    partial void OnWatchedNodeChanged(string? value) => Inspect();

    partial void OnIsLiveChanged(bool value)
    {
        Inspect();
        if (value)
        {
            Replay.Clear();
            _machines.Clear();
            _time = 0;
            return;
        }

        if (Character is { } character)
        {
            _characters?.ClearMocks(character);
        }

        IsPaused = false;
        IsReplayPlaying = false;
        ReplayAgo = 0;
        Shown = null;
        Pose = null;
        Show(null);
        ShowPreview();
    }

    partial void OnCharacterChanged(LiveCharacter? oldValue, LiveCharacter? newValue)
    {
        if (oldValue is not null && IsLive)
        {
            _characters?.ClearMocks(oldValue);
            _characters?.Inspect(oldValue, false, null);
            _parameters.ShowLive(null, []);
            Replay.Clear();
            _machines.Clear();
        }

        Inspect();
    }

    /// <summary>Tells the character shown whether its graph's nodes are inspected: while live and the Pose graph view asks.</summary>
    private void Inspect()
    {
        if (Character is { } character)
        {
            bool nodes = IsLive && InspectsGraph;
            _characters?.Inspect(character, nodes, nodes ? WatchedNode : null);
        }
    }

    /// <summary>A scrub back pauses the character and shows the frame then; a scrub to now shows the newest.</summary>
    partial void OnReplayAgoChanged(float value)
    {
        if (!IsLive)
        {
            return;
        }

        if (value < 0)
        {
            IsPaused = true;
        }

        int index = FindReplayIndex();
        if (index >= 0)
        {
            Show(Replay.Frames[index]);
        }

        Recorded?.Invoke();
    }

    private void ShowPreview()
    {
        Pose = _previewPlayed.Length == 0 ? null : _characters?.Sample(_previewPlayed, _previewSkeleton, _previewTime);
    }

    private void StepTo(int index)
    {
        if (Replay.Newest is not { } newest)
        {
            return;
        }

        int clamped = Math.Clamp(index, 0, Replay.Frames.Count - 1);
        float ago = Replay.Frames[clamped].Time - newest.Time;
        IsReplayPlaying = false;
        ReplayAgo = ago;
    }

    /// <summary>The recorded frame nearest the replay's time, or -1 when nothing is recorded.</summary>
    private int FindReplayIndex()
    {
        if (Replay.Newest is not { } newest)
        {
            return -1;
        }

        float time = newest.Time + ReplayAgo;
        int index = Replay.FindIndex(time);
        if (index + 1 < Replay.Frames.Count && Replay.Frames[index + 1].Time - time < time - Replay.Frames[index].Time)
        {
            index++;
        }

        return index;
    }

    private static void WriteFrame(Utf8JsonWriter writer, LiveFrame frame)
    {
        writer.WriteStartObject();
        writer.WriteNumber("time", frame.Time);
        writer.WriteStartObject("machines");
        foreach (LiveMachine machine in frame.Machines)
        {
            writer.WriteStartObject(machine.Name);
            writer.WriteString("state", machine.State);
            writer.WriteString("playing", machine.Playing);
            writer.WriteNumber("stateTime", machine.StateTime);
            writer.WriteBoolean("blending", machine.InTransition);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        writer.WriteStartObject("parameters");
        foreach ((string name, float value) in frame.Parameters)
        {
            writer.WriteNumber(name, value);
        }

        writer.WriteEndObject();
        writer.WriteStartArray("tags");
        foreach (string tag in frame.Tags)
        {
            writer.WriteStringValue(tag);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static string FormatSeconds(float seconds) => $"{seconds.ToString("0.0", CultureInfo.InvariantCulture)} s";

    /// <summary>
    /// Notes on each machine the state it left last, which lights the arrow it is blending across, and when what its state plays
    /// last started its loop again.
    /// </summary>
    private LiveFrame Follow(LiveFrame frame)
    {
        List<LiveMachine> machines = [];
        foreach (LiveMachine machine in frame.Machines)
        {
            string left = "";
            float loopStart = 0;
            if (_machines.TryGetValue(machine.Name, out LiveMachine? last))
            {
                bool stayed = last.State == machine.State;
                left = stayed ? last.Left : last.State;
                if (stayed)
                {
                    loopStart = machine.Phase < last.Phase ? machine.StateTime : last.LoopStart;
                }
            }

            LiveMachine followed = machine with { Left = left, LoopStart = loopStart };
            _machines[machine.Name] = followed;
            machines.Add(followed);
        }

        return frame with { Machines = machines };
    }

    /// <summary>Lights the frame's state, variation and blending arrow on the machine shown, and its values in the dock; null lights nothing.</summary>
    private void Show(LiveFrame? frame)
    {
        Shown = frame;
        Pose = frame?.Pose;
        LiveMachine? machine = frame?.Find(_states.Machine);
        foreach (SetupStateNode state in _states.States)
        {
            bool live = machine is not null && machine.State == state.Name;
            state.IsLive = live;
            state.LiveTime = live ? FormatSeconds(machine!.StateTime - machine.LoopStart) : "";
            state.LiveStateTime = live ? FormatSeconds(machine!.StateTime) : "";
            state.LiveRow = live ? machine!.Playing : "";
        }

        foreach (SetupArrow arrow in _states.Arrows)
        {
            arrow.IsLive = machine is { InTransition: true } blending && IsCrossing(arrow.Transition, blending);
        }

        if (frame is null)
        {
            _parameters.ShowLive(null, []);
            SetStatus("");
            return;
        }

        _parameters.ShowLive(frame.Parameters, frame.Tags);
        string where = "";
        if (Describe is { } describe)
        {
            where = describe(frame);
        }
        else if (machine is not null)
        {
            where = machine.Shown.Length == 0 ? $" in {machine.State}" : $" in {machine.State}, {machine.Shown}";
        }

        string who = Character?.Name ?? "";
        if (ReplayAgo < 0)
        {
            string ago = (-ReplayAgo).ToString("0.00", CultureInfo.InvariantCulture);
            SetStatus($"Replay: {ago} s ago, {who}{where}");
        }
        else
        {
            SetStatus($"Live: {who}{where}");
        }
    }

    /// <summary>Whether the transition leads into the machine's state from the state it left or a group that holds it.</summary>
    private bool IsCrossing(SetupTransition transition, LiveMachine machine)
    {
        if (transition.To != machine.State)
        {
            return false;
        }

        if (transition.From.Length == 0 || transition.From == machine.Left)
        {
            return true;
        }

        return _states.IsInGroup(machine.Left, transition.From);
    }

    private void SetStatus(string text)
    {
        if (_shownStatus != text)
        {
            _shownStatus = text;
            _status(text);
        }
    }

    private void HandleMocked(string parameter, float value)
    {
        if (Character is { } character)
        {
            _characters?.Mock(character, parameter, value);
        }
    }

    private void HandleFreed(string parameter)
    {
        if (Character is { } character)
        {
            _characters?.Unmock(character, parameter);
        }
    }

    private void HandleTagsMocked(IReadOnlyList<string> tags)
    {
        if (Character is { } character)
        {
            _characters?.MockTags(character, tags);
        }
    }
}
