using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Data;
using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// The music editor: an arrangement on the timeline kit with its cues as bands, the cue bar that triggers them, the transport over
/// the engine's sequencer, the shot layers and their cards, the mixer, the Live dock's asks of the level, and the side panel's Layer,
/// Cue and Marker tabs with the sounds to drop. It wires those parts together; each edit marks the arrangement unsaved through
/// <c>edited</c> and lays every part out again.
/// </summary>
public sealed partial class MusicEditorViewModel : ObservableObject, IDisposable, IArrangementPrompts
{
    /// <summary>The dock's height under the lanes until its grip is dragged.</summary>
    public const double DefaultDockHeight = 236;

    private readonly MusicArrangement _arrangement;
    private readonly Action _hold;
    private readonly JsonTypeInfo _layerType;
    private readonly JsonTypeInfo _cueType;
    private readonly JsonTypeInfo _shotType;
    private readonly FindContentFiles? _files;
    private readonly MusicEditorServices _services;
    private readonly HashSet<string> _listened = new(StringComparer.OrdinalIgnoreCase);
    private bool _restart;
    private bool _fitted;
    private const string MusicIcon = "Music";
    private const string AmbienceIcon = "Wind";

    private SoundHandle _audition = SoundHandle.None;

    public MusicEditorViewModel(string path, string title, MusicArrangement arrangement, JsonTypeInfo arrangementType, JsonTypeInfo layerType, Action edited, ClipCatalog catalog, MusicEditorServices? services = null, FindContentFiles? files = null, UndoHistory? history = null)
    {
        Path = path;
        Title = title;
        _arrangement = arrangement;
        _hold = edited;
        _layerType = layerType;
        _cueType = arrangementType.Options.GetTypeInfo(typeof(MusicCue));
        _shotType = arrangementType.Options.GetTypeInfo(typeof(MusicShot));
        _files = files;
        _services = services ?? new MusicEditorServices();
        Catalog = catalog;
        Groups = new SoundGroups(_services);
        Groups.Changed += RefreshGroups;
        DockHeight = _services.DockHeight();
        Settings = MakeSettings(arrangement, arrangementType, files);
        Arrangement = new ArrangementTimeline(arrangement, catalog, null, path);
        Edits = new ArrangementEdits(Arrangement, EditedOnTimeline, history, this);
        Arrangement.Timeline.Editor = Edits;
        Arrangement.Timeline.SelectionChanged += FollowSelection;
        Layers = [];
        foreach (MusicLayer layer in arrangement.Layers)
        {
            Layers.Add(MakeLayer(layer));
        }

        Mixer = new MusicMixerViewModel(Layers, _services, () => _arrangement.Bus);
        Mixer.Shots = ShotLayers;
        CueBar = new CueBarViewModel(arrangement, Trigger, Ask);
        Transport = new MusicTransportViewModel(path, arrangement, Arrangement.Timeline, _services, Mixer, ShowPlaying, Arrangement.Shots);
        Live = new LiveAsks(arrangement, _services.Tags, AskTag);
        SoundList = new SoundListViewModel(arrangement, catalog, _services, Groups);
        SelectedLayer = Layers.FirstOrDefault();
        Refresh();
        StatusLine = DescribeStatus();
    }

    public string Title { get; }

    public string Path { get; }

    /// <summary>What plays, for the scene viewport's chip: "Street · 12.2", the cue heard and its bar and beat; empty while stopped.</summary>
    [ObservableProperty]
    public partial string ChipText { get; private set; } = string.Empty;

    /// <summary>The status bar's line while the editor is shown: the file, and while playing the cue and shots queued.</summary>
    [ObservableProperty]
    public partial string StatusLine { get; private set; } = string.Empty;

    public ClipCatalog Catalog { get; }

    public ArrangementTimeline Arrangement { get; }

    /// <summary>The arrangement's own values the top bar doesn't hold: its bus, gain and whether it keeps the tempo of the one under it.</summary>
    public DataObjectViewModel Settings { get; }

    public TimelineViewModel Timeline => Arrangement.Timeline;

    public ArrangementEdits Edits { get; }

    public CueBarViewModel CueBar { get; }

    public MusicTransportViewModel Transport { get; }

    public MusicMixerViewModel Mixer { get; }

    public SoundListViewModel SoundList { get; }

    /// <summary>The Live dock's list of the tags the open level asks for.</summary>
    public LiveAsks Live { get; }

    /// <summary>The shot layers: their headers on the lanes and their cards in the Layer tab.</summary>
    public ObservableCollection<ShotViewModel> ShotLayers { get; } = [];

    /// <summary>The project's sound groups, from which layers pick their clips and fills.</summary>
    public SoundGroups Groups { get; }

    public ObservableCollection<MusicLayerViewModel> Layers { get; }

    /// <summary>The lanes' headers from the top: each layer's, then its fills' under it.</summary>
    public ObservableCollection<MusicLaneRow> Rows { get; } = [];

    /// <summary>Shows the prompts of an edit that asks first, such as deleting a cue that holds clips; set by the view.</summary>
    public IArrangementPrompts? Prompts { get; set; }

    [ObservableProperty]
    public partial MusicLayerViewModel? SelectedLayer { get; set; }

    /// <summary>The shot layer the Layer tab shows in place of a layer, as when its lane is picked; null for a layer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedPlace), nameof(ShowsLayerCard), nameof(ShowsShotCard))]
    public partial ShotViewModel? SelectedShot { get; set; }

    /// <summary>Whether the Layer tab is shown with a layer's cards.</summary>
    public bool ShowsLayerCard => SideTab == 0 && SelectedShot is null;

    /// <summary>Whether the Layer tab is shown with a shot layer's cards.</summary>
    public bool ShowsShotCard => SideTab == 0 && SelectedShot is not null;

    /// <summary>The cue the Cue tab shows, or null.</summary>
    [ObservableProperty]
    public partial CueViewModel? SelectedCue { get; set; }

    /// <summary>The marker the Marker tab shows, or null.</summary>
    [ObservableProperty]
    public partial MarkerViewModel? SelectedMarker { get; set; }

    /// <summary>The clip the Clip dock shows, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedInfo), nameof(SelectedFound), nameof(SelectedLength), nameof(HasSelectedClip))]
    public partial ClipPass? SelectedClip { get; set; }

    /// <summary>The tab of the side panel: 0 Layer, 1 Cue, 2 Marker.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsLayerCard), nameof(ShowsShotCard))]
    public partial int SideTab { get; set; }

    /// <summary>The tab of the dock under the lanes: 0 Mixer, 1 Clip, 2 Live.</summary>
    [ObservableProperty]
    public partial int DockTab { get; set; }

    [ObservableProperty]
    public partial bool DockOpen { get; set; } = true;

    [ObservableProperty]
    public partial double DockHeight { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public IReadOnlyList<MusicQuantize> SnapOptions { get; } = Enum.GetValues<MusicQuantize>();

    public MusicQuantize Snap
    {
        get => Arrangement.Snap;
        set
        {
            Arrangement.Snap = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The music's tempo; music keeps a grid and an ambience (a tempo of 0) keeps none, whatever is typed.</summary>
    public decimal Tempo
    {
        get => (decimal)_arrangement.Tempo;
        set
        {
            if (!HasGrid)
            {
                OnPropertyChanged();
                return;
            }

            _arrangement.Tempo = (float)Math.Clamp(value, 1, 400);
            Edited();
        }
    }

    /// <summary>How many seconds a bar lasts, which the ruler's strip of seconds counts by; 0 for an arrangement on the hours.</summary>
    public double BarSeconds => _arrangement.Tempo > 0 ? 60.0 / _arrangement.Tempo * _arrangement.BeatsPerBar : 0;

    public decimal BeatsPerBar
    {
        get => _arrangement.BeatsPerBar;
        set
        {
            _arrangement.BeatsPerBar = (int)Math.Clamp(value, 1, 16);
            Edited();
        }
    }

    public decimal PhraseBars
    {
        get => _arrangement.PhraseBars;
        set
        {
            _arrangement.PhraseBars = (int)Math.Clamp(value, 1, 64);
            Edited();
        }
    }

    public bool HasGrid => Arrangement.HasGrid;

    /// <summary>The kind's icon: music, or an ambience's wind.</summary>
    public string Icon => _arrangement.Tempo > 0 ? MusicIcon : AmbienceIcon;

    /// <summary>The arrangement's own card: music, or an ambience without the grid's settings.</summary>
    private DataObjectViewModel MakeSettings(MusicArrangement arrangement, JsonTypeInfo arrangementType, FindContentFiles? files)
    {
        List<string> hidden = ["layers", "cues", "markers", "shots", "tempo", "beatsPerBar", "phraseBars"];
        if (arrangement.Tempo > 0)
        {
            return new DataObjectViewModel("Music", arrangement, arrangementType, Edited, files, hidden) { Icon = MusicIcon };
        }

        hidden.Add("tempoFromBelow");
        return new DataObjectViewModel("Ambience", arrangement, arrangementType, Edited, files, hidden) { Icon = AmbienceIcon };
    }

    public bool HasLayers => Layers.Count > 0;

    /// <summary>Where the selected layer is, under its name in the panel: "Street / layer 1".</summary>
    public string SelectedPlace
    {
        get
        {
            if (SelectedShot is { } shot)
            {
                int index = ShotLayers.IndexOf(shot) + 1;
                return $"{Title} / shot layer {index}";
            }

            if (SelectedLayer is not { } selected)
            {
                return string.Empty;
            }

            int place = Layers.IndexOf(selected) + 1;
            return $"{Title} / layer {place}";
        }
    }

    public ClipInfo? SelectedInfo => SelectedClip is { } clip ? Catalog.Find(clip.Clip.Sound) : null;

    public bool HasSelectedClip => SelectedClip is not null;

    public string SelectedFound => SelectedInfo is { } info ? $"{SoundList.FoundTempo(info):0.0} BPM" : "—";

    public string SelectedLength => SelectedInfo is { } info ? $"{info.Seconds:0.00} s" : "—";

    Task<CueDeleteChoice> IArrangementPrompts.AskDeleteCue(string cue, int clips)
    {
        if (Prompts is null)
        {
            return Task.FromResult(CueDeleteChoice.KeepClips);
        }

        return Prompts.AskDeleteCue(cue, clips);
    }

    Task<bool> IArrangementPrompts.Confirm(string question, string detail, string yes, string no)
    {
        if (Prompts is null)
        {
            return Task.FromResult(false);
        }

        return Prompts.Confirm(question, detail, yes, no);
    }

    Task<string?> IArrangementPrompts.AskName(string question, string name)
    {
        if (Prompts is null)
        {
            return Task.FromResult<string?>(null);
        }

        return Prompts.AskName(question, name);
    }

    /// <summary>Runs the preview a step; an edit made while playing is heard from the loop's next pass.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (_restart)
        {
            _restart = false;
            Transport.RestartOnNextPass();
        }

        Transport.Tick(elapsed);
        SoundList.Tick(elapsed);
        double units = Transport.UnitsIn(elapsed);
        Arrangement.Shots.Tick(units);
        if (Arrangement.ShowShots())
        {
            Timeline.Repaint();
        }

        ChipText = DescribePlaying();
        StatusLine = DescribeStatus();
    }

    /// <summary>
    /// Asks for what the scene's listener hears where it stands, as the game does while the fox walks: the tags of the areas it
    /// stands in, each once, letting go of those it left.
    /// </summary>
    public void Listen(IReadOnlyCollection<string> tags)
    {
        HashSet<string> now = new(tags, StringComparer.OrdinalIgnoreCase);
        foreach (string left in _listened.Where(tag => !now.Contains(tag)).ToList())
        {
            _listened.Remove(left);
            Live.Ask(left, false);
        }

        foreach (string tag in now)
        {
            if (_listened.Add(tag))
            {
                Live.Ask(tag, true);
            }
        }
    }

    /// <summary>Lets go of everything the listener asked for.</summary>
    public void StopListening() => Listen([]);

    /// <summary>
    /// Asks before deleting sound files from the project, with the sounds written beside them for their groups, naming the clips
    /// and shots of this arrangement left without a sound.
    /// </summary>
    public async Task DeleteSounds(IReadOnlyCollection<string> paths)
    {
        if (paths.Count == 0 || _services.Delete is not { } delete)
        {
            return;
        }

        string question = paths.Count == 1 ? "Delete 1 sound?" : $"Delete {paths.Count} sounds?";
        string detail = paths.Count == 1 ? "It leaves the project's Content for good." : "They leave the project's Content for good.";
        int clips = paths.Sum(path => Groups.CountClipsUsing(path, _arrangement, Path, null));
        int shots = _arrangement.Shots.Count(shot => paths.Contains(shot.Sound, StringComparer.OrdinalIgnoreCase));
        if (clips + shots > 0)
        {
            List<string> users = [];
            if (clips > 0)
            {
                users.Add(clips == 1 ? "1 clip" : $"{clips} clips");
            }

            if (shots > 0)
            {
                users.Add(shots == 1 ? "1 shot" : $"{shots} shots");
            }

            string verb = clips + shots == 1 ? "plays" : "play";
            string them = clips + shots == 1 ? "it is" : "they are";
            detail += $" {string.Join(" and ", users)} here {verb} nothing until {them} given another sound.";
        }

        IArrangementPrompts prompts = this;
        if (!await prompts.Confirm(question, detail, "Delete"))
        {
            return;
        }

        foreach (string path in paths)
        {
            string? wrapper = Groups.WrapperOf(path);
            delete(path);
            if (wrapper is not null)
            {
                delete(wrapper);
            }
        }

        Groups.Refresh();
        SoundList.Refresh();
    }

    /// <summary>Lays every part out again after the arrangement changed.</summary>
    public void Refresh()
    {
        Catalog.Forget();
        Arrangement.Refresh();
        RefreshParts();
    }

    /// <summary>Shows the whole arrangement the first time the lanes have a width; later views keep the zoom left.</summary>
    public void FitOnce()
    {
        if (_fitted)
        {
            return;
        }

        _fitted = true;
        Timeline.Fit();
    }

    /// <summary>Presses the cue of a number key while the lanes have focus; false when there is none.</summary>
    public bool PressKey(int number) => CueBar.PressKey(number);

    /// <summary>
    /// Drops a sound on the lanes: on a layer's lane a clip (on a scatter layer's, one more sound for it to throw), on a fills lane a fill, below them a new layer named after it. A sound in
    /// no group joins the group of the lane it lands on; one in another group moves to it only when the user says so.
    /// </summary>
    public async Task DropSound(string file, TimelineLane? lane, double time)
    {
        switch (lane?.Source)
        {
            case MusicShot:
            case null when ReferenceEquals(lane, Arrangement.AddShotLane):
                MusicShot owner = Edits.AddShotLayer(file);
                Edits.AddShotBlock(owner, time);
                ShowShot(owner);
                break;
            case MusicLayer { Scatters: true }:
                Status = "A scatter layer throws the sounds of its Scatter card: it takes none on its lane.";
                break;
            case MusicLayer layer:
                if (!await JoinGroup(file, layer.Group, layer))
                {
                    return;
                }

                Edits.DropClip(layer, file, time);
                Select(layer);
                break;
            case LayerFills fills:
                if (!await JoinGroup(file, fills.Layer.Group, fills.Layer))
                {
                    return;
                }

                if (Edits.DropFill(fills.Layer, file, time) is null)
                {
                    Status = "Fills play at a cue's edge: make a cue first.";
                }

                break;
            default:
                MusicLayer made = new() { Name = System.IO.Path.GetFileNameWithoutExtension(file) };
                _arrangement.Layers.Add(made);
                Layers.Add(MakeLayer(made));
                Edits.DropClip(made, file, time);
                Select(made);
                break;
        }
    }

    /// <summary>Puts sounds in a group, taking them out of the one they were in.</summary>
    public void SetGroup(IReadOnlyCollection<string> paths, Tag group) => Groups.SetGroup(paths, group);

    /// <summary>Takes sounds out of their groups, asking first when clips use them.</summary>
    public async Task RemoveFromGroup(IReadOnlyCollection<string> paths)
    {
        int clips = paths.Sum(path => Groups.CountClipsUsing(path, _arrangement, Path, null));
        if (clips > 0)
        {
            string question = paths.Count == 1 ? "Take 1 sound out of its group?" : $"Take {paths.Count} sounds out of their groups?";
            string them = paths.Count == 1 ? "it" : "them";
            string uses = clips == 1 ? "1 clip uses" : $"{clips} clips use";
            string keeps = clips == 1 ? "keeps its sound" : "keep their sounds";
            IArrangementPrompts prompts = this;
            if (!await prompts.Confirm(question, $"{uses} {them} and {keeps}.", "Take out"))
            {
                return;
            }
        }

        Groups.SetGroup(paths, Tag.None);
    }

    /// <summary>Asks for a new group's name and puts the sounds given in it.</summary>
    public async Task NewGroup(IReadOnlyCollection<string> paths)
    {
        IArrangementPrompts prompts = this;
        string? name = await prompts.AskName("New group", $"Group {Groups.All.Count + 1}");
        if (name is null)
        {
            return;
        }

        Tag group = Groups.AddGroup(name);
        if (group.IsValid && paths.Count > 0)
        {
            Groups.SetGroup(paths, group);
        }
    }

    /// <summary>Asks for a group's new name and renames it in the project's files, its sounds and the layers.</summary>
    public async Task RenameGroup(Tag group)
    {
        string current = SoundGroups.NameOf(group);
        IArrangementPrompts prompts = this;
        string? name = await prompts.AskName($"Rename the group {current}", current);
        if (name is null)
        {
            return;
        }

        if (!Groups.RenameGroup(group, name, _arrangement, out string? why))
        {
            Status = why ?? $"The group can't be renamed {name}.";
            return;
        }

        Edited();
    }

    /// <summary>Deletes a group from its sounds and the layers, asking first and naming the layers that pick from it.</summary>
    public async Task DeleteGroup(Tag group)
    {
        IReadOnlyList<string> layers = Groups.LayersUsing(group, _arrangement);
        if (layers.Count > 0)
        {
            string name = SoundGroups.NameOf(group);
            string detail = layers.Count == 1
                ? $"{layers[0]} picks from it; it keeps its clips and fills."
                : $"{JoinNames(layers)} pick from it; they keep their clips and fills.";
            IArrangementPrompts prompts = this;
            if (!await prompts.Confirm($"Delete the group {name}?", detail, "Delete"))
            {
                return;
            }
        }

        if (!Groups.DeleteGroup(group, _arrangement, out string? why))
        {
            Status = why ?? "The group can't be deleted.";
        }

        Edited();
    }

    /// <summary>Whether sounds dropped on a lane are taken: a scatter layer's lane takes none, so the pointer shows a drop is refused.</summary>
    public bool TakesSounds(TimelineLane? lane) => lane?.Source is not MusicLayer { Scatters: true };

    /// <summary>
    /// Puts an empty clip of a bar on a layer's lane from the beat at a time, as a double click on its free bars does; on a shot
    /// layer's lane, a block.
    /// </summary>
    public MusicClip? AddEmptyClip(TimelineLane lane, double time)
    {
        if (lane.Source is MusicShot shot)
        {
            Edits.AddShotBlock(shot, time);
            return null;
        }

        if (lane.Source is not MusicLayer layer)
        {
            return null;
        }

        MusicClip? made = Edits.AddEmptyClip(layer, time);
        if (made is null)
        {
            Status = "An empty clip goes on a layer's free bars.";
        }

        return made;
    }

    /// <summary>What the lanes' menu offers for a right click on a lane, on an item or not, at a time, with what is picked then.</summary>
    public LaneMenu DescribeMenu(TimelineLane? lane, bool onItem, double time)
    {
        object? addTo = null;
        if (!onItem && lane?.Source is MusicLayer layer && (HasGrid || layer.Scatters))
        {
            addTo = layer;
        }
        else if (!onItem && lane?.Source is MusicShot shot)
        {
            addTo = shot;
        }

        List<TimelineItem> picked = [.. Timeline.SelectedItems];
        List<ClipPass> sections = [.. picked.Select(item => item.Source).OfType<ClipPass>()];
        string? remove = null;
        string? whole = null;
        if (sections.Count > 0 && sections.All(section => section.Layer.Scatters))
        {
            remove = sections.Count == 1 ? "Remove this region" : $"Remove {sections.Count} regions";
        }
        else if (sections.Count > 0)
        {
            remove = sections.Count == 1 ? "Remove this section" : $"Remove {sections.Count} sections";
            int loops = sections.Select(section => section.Clip).Distinct().Count();
            whole = loops == 1 ? "Remove the whole loop" : $"Remove {loops} whole loops";
        }
        else if (picked.Count > 0 && picked.All(item => item.Source is ShotBlock))
        {
            remove = picked.Count == 1 ? "Remove this block" : $"Remove {picked.Count} blocks";
        }
        else if (picked.Count > 0)
        {
            remove = "Remove";
        }

        return new LaneMenu(addTo, time, remove, whole);
    }

    /// <summary>The list a clip's triangle opens, or null for an item that is not a clip.</summary>
    public ClipChoicesViewModel? OpenChoices(TimelineItem item)
    {
        if (item.Source is not ClipPass pass || pass.Layer.Scatters)
        {
            return null;
        }

        return new ClipChoicesViewModel(pass, Arrangement, Groups, Edits);
    }

    /// <summary>Swaps a clip to the next sound of its layer's group (1) or the one before (-1), as the wheel over its triangle does.</summary>
    public void StepChoices(TimelineItem item, int step) => OpenChoices(item)?.Step(step);

    /// <summary>Plays a sound file as it is through the preview, as a row of a clip's choices does under the pointer; null stops it.</summary>
    public void Audition(string? file)
    {
        if (_services.Preview?.Invoke() is not { } preview)
        {
            return;
        }

        preview.Audio.Stop(_audition);
        _audition = SoundHandle.None;
        if (file is not null)
        {
            _audition = preview.Audio.Play(file);
        }
    }

    /// <summary>Shows a layer in the Layer tab, where its group is picked.</summary>
    public void ShowGroupOf(MusicLayer layer)
    {
        Select(layer);
        SideTab = 0;
    }

    /// <summary>Puts a sound on the selected layer at the cursor, or on a new layer when none is selected; with a shot layer shown, a block of its sound's layer.</summary>
    public Task DropOnSelected(string file)
    {
        if (SelectedShot is { } shot)
        {
            TimelineLane? own = Timeline.Lanes.FirstOrDefault(each => each.Source == shot.Shot);
            return DropSound(file, own, Timeline.Cursor);
        }

        TimelineLane? lane = Timeline.Lanes.FirstOrDefault(each => SelectedLayer is { } selected && each.Source == selected.Layer);
        return DropSound(file, lane, Timeline.Cursor);
    }

    /// <summary>Imports sound files from the disk into the project's Content and lists them.</summary>
    public int Import(IReadOnlyList<string> files)
    {
        if (_services.Import is null)
        {
            Status = "This project can't import sound files.";
            return 0;
        }

        IReadOnlyList<string> imported = _services.Import(files);
        SoundList.Refresh();
        Status = imported.Count == 1 ? $"Imported {imported[0]}" : $"Imported {imported.Count} sound files";
        return imported.Count;
    }

    /// <summary>Imports sound files dropped on the lanes and drops the first where they fell, the rest as new layers.</summary>
    public async Task ImportAndDrop(IReadOnlyList<string> files, TimelineLane? lane, double time)
    {
        if (_services.Import is null)
        {
            Status = "This project can't import sound files.";
            return;
        }

        IReadOnlyList<string> imported = _services.Import(files);
        SoundList.Refresh();
        Status = $"Imported {imported.Count} sound file(s)";
        for (int index = 0; index < imported.Count; index++)
        {
            TimelineLane? target = index == 0 ? lane : null;
            await DropSound(imported[index], target, time);
        }
    }

    public void OpenFile(string path) => _services.Open?.Invoke(path);

    /// <summary>Shows a content file in the Content drawer.</summary>
    public void Reveal(string path) => _services.Reveal?.Invoke(path);

    /// <summary>Picks a layer by its header and shows it in the Layer tab.</summary>
    public void SelectLayer(MusicLayerViewModel layer)
    {
        SelectedShot = null;
        SelectedLayer = layer;
        SideTab = 0;
        MarkSelectedLane();
    }

    /// <summary>Picks a shot layer by its header and shows its cards in the Layer tab.</summary>
    public void SelectShot(ShotViewModel shot)
    {
        SelectedShot = shot;
        SideTab = 0;
        MarkSelectedLane();
    }

    /// <summary>Adds a shot layer with no sound yet, picked in its Shot card, and shows it.</summary>
    [RelayCommand]
    public void AddShotLayer()
    {
        int number = _arrangement.Shots.Count + 1;
        string name = $"Shot {number}";
        while (_arrangement.Shots.Any(shot => string.Equals(shot.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            number++;
            name = $"Shot {number}";
        }

        MusicShot made = new() { Name = name };
        _arrangement.Shots.Add(made);
        Edited();
        ShowShot(made);
    }

    /// <summary>Takes the shot layer shown off the arrangement with its blocks.</summary>
    [RelayCommand]
    public void RemoveShotLayer()
    {
        if (SelectedShot is { } shot)
        {
            RemoveShot(shot.Shot);
        }
    }

    /// <summary>Takes a shot layer off the arrangement with its blocks.</summary>
    public void RemoveShot(MusicShot shot)
    {
        _arrangement.Shots.Remove(shot);
        Edited();
        if (SelectedShot?.Shot == shot)
        {
            SelectedShot = null;
            MarkSelectedLane();
        }
    }

    /// <summary>Collapses a layer's or a shot layer's lane to its name over a thin meter, or opens it again.</summary>
    public void ToggleCollapsed(MusicLaneRow row)
    {
        object? source = row.Lane.Source;
        if (source is not (MusicLayer or MusicShot))
        {
            return;
        }

        bool collapsed = Arrangement.IsCollapsed(source);
        Arrangement.SetCollapsed(source, !collapsed);
        RefreshRows();
    }

    /// <summary>The theme colour of what a tag brings in here: the cue it triggers, else the layer or the shot it fires; null for nothing.</summary>
    public string? FindTint(string tag)
    {
        Tag asked = new(tag);
        if (_arrangement.Cues.FirstOrDefault(cue => cue.IsAskedBy(asked)) is { } cue)
        {
            return CuePalette.Nearest(cue.Color).ThemeKey;
        }

        int layer = _arrangement.Layers.FindIndex(each => each.IsAskedBy(asked));
        if (layer >= 0)
        {
            return ArrangementTimeline.LayerTint(layer);
        }

        if (_arrangement.Shots.Any(shot => shot.Triggers.Any(trigger => asked.MatchesTag(trigger))))
        {
            return ArrangementTimeline.ShotTint;
        }

        return null;
    }

    /// <summary>Triggers the shot layer shown: its next block is queued while the music plays; stopped, its sound plays once.</summary>
    [RelayCommand]
    public void TriggerShot()
    {
        if (SelectedShot is not { } shot)
        {
            return;
        }

        if (Transport.IsPlaying)
        {
            Transport.FireShot(shot.Shot);
            return;
        }

        Audition(shot.Shot.Sound);
    }

    [RelayCommand]
    private void AddLayer()
    {
        MusicLayer layer = new() { Name = $"Layer {Layers.Count + 1}" };
        _arrangement.Layers.Add(layer);
        MusicLayerViewModel model = MakeLayer(layer);
        Layers.Add(model);
        SelectedLayer = model;
        Edited();
    }

    [RelayCommand]
    private void RemoveLayer()
    {
        if (SelectedLayer is not { } selected)
        {
            return;
        }

        int index = Layers.IndexOf(selected);
        _arrangement.Layers.Remove(selected.Layer);
        Layers.Remove(selected);
        SelectedLayer = Layers.Count > 0 ? Layers[Math.Min(index, Layers.Count - 1)] : null;
        Edited();
    }

    [RelayCommand]
    private void MoveUp() => MoveLayer(-1);

    [RelayCommand]
    private void MoveDown() => MoveLayer(1);

    /// <summary>Places a marker at the cursor, on the selected layer.</summary>
    [RelayCommand]
    private void AddMarker()
    {
        MusicMarker marker = Edits.AddMarker(Timeline.Cursor, SelectedLayer?.Layer);
        ShowMarker(marker);
    }

    [RelayCommand]
    private void ShowMixer() => ShowDock(0);

    [RelayCommand]
    private void ShowClip() => ShowDock(1);

    [RelayCommand]
    private void ShowLive() => ShowDock(2);

    /// <summary>Sets the clip's layer to the tempo its file's length says, so it is stretched only when it truly differs.</summary>
    [RelayCommand]
    private void FitToCue()
    {
        if (SelectedInfo is not { } info || SelectedClip is not { } clip)
        {
            return;
        }

        clip.Layer.Tempo = (float)Math.Round(SoundList.FoundTempo(info), 2);
        Edited();
    }

    [RelayCommand]
    private void ClearStretch()
    {
        if (SelectedClip is { } clip)
        {
            clip.Layer.Tempo = 0;
            Edited();
        }
    }

    private void ShowDock(int tab)
    {
        DockTab = tab;
        DockOpen = true;
    }

    /// <summary>Reads again what the open level asks for, for the Live dock.</summary>
    public void RefreshLive()
    {
        string? level = _services.Level();
        IReadOnlyList<MusicAreaAsks> areas = _services.Areas();
        IReadOnlyList<MusicScriptAsks> scripts = _services.Scripts();
        Live.Refresh(level, areas, scripts);
    }

    private void MoveLayer(int by)
    {
        if (SelectedLayer is not { } selected)
        {
            return;
        }

        int index = Layers.IndexOf(selected);
        MoveLayerTo(selected, index + by);
    }

    /// <summary>Moves a layer to a place among the layers, as dragging its header does, and picks it.</summary>
    public void MoveLayerTo(MusicLayerViewModel layer, int target)
    {
        int index = Layers.IndexOf(layer);
        if (index < 0 || target < 0 || target >= Layers.Count || target == index)
        {
            return;
        }

        SelectedLayer = layer;
        Layers.Move(index, target);
        _arrangement.Layers.RemoveAt(index);
        _arrangement.Layers.Insert(target, layer.Layer);
        Edited();
    }

    /// <summary>
    /// Where a layer dragged by its header lands with the pointer at a height over the rows: between the layers whose middles are
    /// either side of it, a layer's fills lane going with it.
    /// </summary>
    public LayerDrop FindLayerDrop(MusicLayerViewModel layer, double y)
    {
        List<(double Top, double Bottom)> blocks = [];
        double top = 0;
        foreach (MusicLaneRow row in Rows)
        {
            double bottom = top + row.Height;
            if (row.Layer is not null && !row.IsSub)
            {
                blocks.Add((top, bottom));
            }
            else if (row.IsSub && blocks.Count > 0)
            {
                blocks[^1] = (blocks[^1].Top, bottom);
            }

            top = bottom;
        }

        int slot = 0;
        while (slot < blocks.Count && (blocks[slot].Top + blocks[slot].Bottom) / 2 < y)
        {
            slot++;
        }

        double line = 0;
        if (slot < blocks.Count)
        {
            line = blocks[slot].Top;
        }
        else if (blocks.Count > 0)
        {
            line = blocks[^1].Bottom;
        }

        int index = Layers.IndexOf(layer);
        int target = slot > index ? slot - 1 : slot;
        return new LayerDrop(target, line);
    }

    /// <summary>Makes the layers' rows taller by turns of the wheel with Ctrl (shorter for turns back).</summary>
    public void ScaleLanes(double notches)
    {
        Arrangement.ScaleLanes(notches);
        RefreshRows();
    }

    /// <summary>Asks before scatter takes a layer's loops away.</summary>
    private Task<bool> ConfirmScatter(MusicLayer layer, int loops)
    {
        if (Prompts is null)
        {
            return Task.FromResult(true);
        }

        string unit = loops == 1 ? "loop" : "loops";
        string name = layer.Name.Length > 0 ? layer.Name : "this layer";
        string question = $"Scatter {name}? Its {loops} {unit} will be lost.";
        return Prompts.Confirm(question, "A scatter layer throws single sounds around the listener in its regions, in place of loops.", "Yes", "No");
    }

    private MusicLayerViewModel MakeLayer(MusicLayer layer)
    {
        MusicLayerViewModel model = new(layer, _layerType, Edited, _files, () => _arrangement.Tempo, () => _arrangement.Bus, _hold, Groups);
        model.MixChanged += changed => Mixer.PushLayer(changed);
        model.GroupChanged += changed => _ = OfferGroup(changed.Layer);
        model.ConfirmScatter = loops => ConfirmScatter(layer, loops);
        model.WholeRegion = Edits.MakeWholeRegion;
        return model;
    }

    private static string JoinNames(IReadOnlyList<string> names)
    {
        string head = string.Join(", ", names.Take(names.Count - 1));
        return $"{head} and {names[^1]}";
    }

    /// <summary>
    /// Puts a sound dropped on a lane of a group in it: silently when it is in none, after asking when it is in another, since that
    /// takes it from the layers set to the other. False when the user said no, so nothing is dropped.
    /// </summary>
    private async Task<bool> JoinGroup(string file, Tag group, MusicLayer layer)
    {
        Tag current = Groups.GroupOf(file);
        if (!group.IsValid || current == group)
        {
            return true;
        }

        if (current.IsValid)
        {
            string from = SoundGroups.NameOf(current);
            string to = SoundGroups.NameOf(group);
            int clips = Groups.CountClipsUsing(file, _arrangement, Path, layer);
            string uses = clips == 1 ? "1 clip elsewhere uses it." : $"{clips} clips elsewhere use it.";
            IArrangementPrompts prompts = this;
            if (!await prompts.Confirm($"This sound is in {from}. Change its group to {to}?", $"{uses} Layers set to {from} no longer list it.", "Change group"))
            {
                return false;
            }
        }

        Groups.SetGroup([file], group);
        return true;
    }

    /// <summary>Offers to add the sounds of a layer's clips outside its new group to it.</summary>
    private async Task OfferGroup(MusicLayer layer)
    {
        Tag group = layer.Group;
        if (!group.IsValid)
        {
            return;
        }

        List<MusicClip> outside = layer.Clips.Where(clip => Groups.GroupOf(clip.Sound) != group).ToList();
        if (outside.Count == 0)
        {
            return;
        }

        string name = SoundGroups.NameOf(group);
        string question = outside.Count == 1
            ? $"1 clip on {layer.Name} uses a sound outside {name}. Add that sound to it?"
            : $"{outside.Count} clips on {layer.Name} use sounds outside {name}. Add those sounds to it?";
        IArrangementPrompts prompts = this;
        if (await prompts.Confirm(question, "A sound is in one group at a time, so this takes them out of any other.", "Add them"))
        {
            List<string> sounds = outside.Select(clip => clip.Sound).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Groups.SetGroup(sounds, group);
        }
    }

    /// <summary>A sound changed group or a group came or went: the layers' group fields and texts follow.</summary>
    /// <summary>The cue heard, else the arrangement, with the bar and beat it plays; an ambience gives its hour. Empty while stopped.</summary>
    private string DescribePlaying()
    {
        if (!Transport.IsPlaying)
        {
            return string.Empty;
        }

        string name = Transport.State.Live ?? Title;
        if (Transport.IsHours)
        {
            return $"{name} · {Transport.PositionText}";
        }

        double position = Math.Max(Transport.Position, 0);
        int bar = (int)Math.Floor(position);
        int beats = Math.Max(_arrangement.BeatsPerBar, 1);
        int beat = Math.Clamp((int)Math.Floor((position - bar) * beats), 0, beats - 1);
        return string.Create(CultureInfo.InvariantCulture, $"{name} · {bar + 1}.{beat + 1}");
    }

    /// <summary>"Street.fvmusic · Inn queued, starts after Street bar 8 · Crash queued for bar 7", or the transport's message while stopped.</summary>
    private string DescribeStatus()
    {
        List<string> parts = [System.IO.Path.GetFileName(Path)];
        if (!Transport.IsPlaying)
        {
            if (Transport.Status.Length > 0)
            {
                parts.Add(Transport.Status);
            }

            return string.Join(" · ", parts);
        }

        CuePlayState state = Transport.State;
        if (state.Queued is { } queued)
        {
            if (state.Live is { } live && !double.IsNaN(state.BarsToChange))
            {
                double change = Math.Round(Transport.Position + state.BarsToChange);
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{queued} queued, starts after {live} bar {change:0}"));
            }
            else
            {
                parts.Add($"{queued} queued");
            }
        }

        foreach ((MusicShot shot, int block) in Arrangement.Shots.GetQueued())
        {
            if (block >= 0 && block < shot.Blocks.Count)
            {
                parts.Add(string.Create(CultureInfo.InvariantCulture, $"{shot.Name} queued for bar {shot.Blocks[block].Bar:0.##}"));
            }
        }

        return string.Join(" · ", parts);
    }

    private void RefreshGroups()
    {
        foreach (MusicLayerViewModel layer in Layers)
        {
            layer.Refresh(_arrangement);
        }
    }

    private void Trigger(MusicCue cue) => Transport.Trigger(cue);

    private void Ask(MusicLayer layer, bool on)
    {
        Transport.Ask(layer, on);
        Arrangement.ShowAsked(layer, on);
    }

    /// <summary>Asks for a tag from the Live dock: a layer's own tag through its toggle on the cue bar, any other straight to the preview.</summary>
    private void AskTag(Tag tag, bool on)
    {
        LayerToggleViewModel? toggle = CueBar.Layers.FirstOrDefault(each => each.Layer.Triggers.Count > 0 && each.Layer.Triggers[0] == tag);
        if (toggle is null)
        {
            Transport.AskTag(tag, on);
            return;
        }

        toggle.IsOn = on;
        Ask(toggle.Layer, on);
    }

    /// <summary>Builds the shot layers' headers and cards again when the shot layers changed, else reads them again.</summary>
    private void RefreshShots()
    {
        bool same = ShotLayers.Count == _arrangement.Shots.Count && ShotLayers.Select(row => row.Shot).SequenceEqual(_arrangement.Shots);
        if (same)
        {
            foreach (ShotViewModel row in ShotLayers)
            {
                row.Refresh();
            }

            return;
        }

        MusicShot? selected = SelectedShot?.Shot;
        ShotLayers.Clear();
        foreach (MusicShot shot in _arrangement.Shots)
        {
            ShotLayers.Add(new ShotViewModel(shot, _arrangement, _shotType, Edited, _files, _hold));
        }

        SelectedShot = ShotLayers.FirstOrDefault(row => row.Shot == selected);
    }

    private void ShowShot(MusicShot shot)
    {
        RefreshShots();
        if (ShotLayers.FirstOrDefault(row => row.Shot == shot) is { } model)
        {
            SelectShot(model);
        }
    }

    private void ShowPlaying(CuePlayState state)
    {
        Arrangement.ShowPlaying(state);
        CueBar.Show(state);
        SelectedCue?.Show(state);
    }

    /// <summary>An edit from the side panel or the mixer: marked unsaved, laid out again, and heard on the next step while playing.</summary>
    private void Edited()
    {
        _hold();
        Refresh();
    }

    /// <summary>An edit from the timeline, which lays itself out again.</summary>
    private void EditedOnTimeline()
    {
        _hold();
        RefreshParts();
    }

    private void RefreshParts()
    {
        for (int index = 0; index < Layers.Count; index++)
        {
            Layers[index].Index = index;
            Layers[index].Refresh(_arrangement);
        }

        RefreshShots();
        RefreshRows();
        CueBar.Refresh();
        Transport.Refresh();
        SoundList.Refresh();
        RefreshSelection();
        _restart = Transport.IsPlaying;
        OnPropertyChanged(nameof(Tempo));
        OnPropertyChanged(nameof(BeatsPerBar));
        OnPropertyChanged(nameof(PhraseBars));
        OnPropertyChanged(nameof(HasGrid));
        OnPropertyChanged(nameof(BarSeconds));
        OnPropertyChanged(nameof(HasLayers));
        OnPropertyChanged(nameof(SelectedPlace));
    }

    /// <summary>Keeps the side panel's cue, marker and clip while they are still in the arrangement, and lets them go when deleted.</summary>
    private void RefreshSelection()
    {
        if (SelectedCue is { } cue)
        {
            if (_arrangement.Cues.Contains(cue.Cue))
            {
                cue.Refresh();
            }
            else
            {
                SelectedCue = null;
            }
        }

        if (SelectedMarker is { } marker)
        {
            if (_arrangement.Markers.Contains(marker.Marker))
            {
                marker.Refresh();
            }
            else
            {
                SelectedMarker = null;
            }
        }

        if (SelectedClip is { } clip && !clip.Layer.Clips.Contains(clip.Clip))
        {
            SelectedClip = null;
        }

        if (SelectedLayer is { } layer && !Layers.Contains(layer))
        {
            SelectedLayer = Layers.FirstOrDefault();
        }
    }

    private void RefreshRows()
    {
        Rows.Clear();
        foreach (TimelineRow row in Timeline.GetRows())
        {
            MusicLayerViewModel? layer = null;
            ShotViewModel? shot = null;
            if (row.Lane.Source is MusicLayer own)
            {
                layer = Layers.FirstOrDefault(each => each.Layer == own);
            }
            else if (row.Lane.Source is MusicShot ownShot)
            {
                shot = ShotLayers.FirstOrDefault(each => each.Shot == ownShot);
            }

            MusicLaneRowKind kind = MusicLaneRowKind.Lane;
            if (ReferenceEquals(row.Lane, Arrangement.AddLane))
            {
                kind = MusicLaneRowKind.AddLayer;
            }
            else if (ReferenceEquals(row.Lane, Arrangement.AddShotLane))
            {
                kind = MusicLaneRowKind.AddShotLayer;
            }

            bool collapsed = Arrangement.IsCollapsed(row.Lane.Source);
            Rows.Add(new MusicLaneRow(row.Lane, layer, row.Depth > 0, kind, shot, collapsed));
        }

        MarkSelectedLane();
    }

    private void MarkSelectedLane()
    {
        foreach (MusicLaneRow row in Rows)
        {
            bool selected = row.Layer is not null && row.Layer == SelectedLayer && SelectedShot is null;
            if (row.Shot is not null)
            {
                selected = row.Shot == SelectedShot;
            }

            row.Lane.IsSelected = selected;
            row.IsSelected = selected;
        }

        Timeline.Invalidate();
    }

    /// <summary>Follows what was picked on the timeline into the side panel and the dock.</summary>
    private void FollowSelection()
    {
        if (Timeline.SelectedRegion?.Source is MusicCue cue)
        {
            ShowCue(cue);
            return;
        }

        TimelineItem? item = Timeline.SelectedItems.FirstOrDefault();
        switch (item?.Source)
        {
            case ClipPass pass:
                Select(pass.Layer);
                SelectedClip = pass;
                break;
            case MusicFill fill:
                MusicLayer? owner = _arrangement.Layers.FirstOrDefault(layer => layer.Fills.Contains(fill));
                if (owner is not null)
                {
                    Select(owner);
                }

                break;
            case MusicMarker marker:
                ShowMarker(marker);
                break;
            case ShotBlock block:
                ShowShot(block.Shot);
                break;
        }
    }

    private void Select(MusicLayer layer)
    {
        if (Layers.FirstOrDefault(each => each.Layer == layer) is { } model)
        {
            SelectLayer(model);
        }
    }

    private void ShowCue(MusicCue cue)
    {
        IReadOnlyList<MusicAreaAsks> areas = _services.Areas();
        CueViewModel shown = new(cue, _arrangement, Title, _cueType, Edited, Trigger, Edits.DeleteCueAsking, areas, _files);
        shown.Show(Transport.State);
        SelectedCue = shown;
        SideTab = 1;
    }

    private void ShowMarker(MusicMarker marker)
    {
        SelectedMarker = new MarkerViewModel(marker, _arrangement, Title, Edited, RemoveMarker);
        SideTab = 2;
    }

    private void RemoveMarker(MusicMarker marker)
    {
        _arrangement.Markers.Remove(marker);
        Edited();
    }

    partial void OnSelectedLayerChanged(MusicLayerViewModel? oldValue, MusicLayerViewModel? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;
        OnPropertyChanged(nameof(SelectedPlace));
        MarkSelectedLane();
    }

    partial void OnDockTabChanged(int value)
    {
        if (value == 2)
        {
            RefreshLive();
        }
    }

    partial void OnDockHeightChanged(double value) => _services.SetDockHeight?.Invoke(value);

    public void Dispose()
    {
        SoundList.StopPlaying();
        Transport.Close();
    }
}
