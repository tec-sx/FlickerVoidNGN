using System.Collections.ObjectModel;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Core.Data;
using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Editor.Core.Undo;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// The music editor: an arrangement on the timeline kit with its cues as bands, the cue bar that triggers them, the transport over
/// the engine's sequencer, the mixer, and the side panel's Layer, Cue and Marker tabs with the sounds to drop. It wires those parts
/// together; each edit marks the arrangement unsaved through <c>edited</c> and lays every part out again.
/// </summary>
public sealed partial class MusicEditorViewModel : ObservableObject, IDisposable, IArrangementPrompts
{
    /// <summary>The dock's height under the lanes until its grip is dragged.</summary>
    public const double DefaultDockHeight = 236;

    private readonly MusicArrangement _arrangement;
    private readonly Action _hold;
    private readonly JsonTypeInfo _layerType;
    private readonly JsonTypeInfo _cueType;
    private readonly FindContentFiles? _files;
    private readonly MusicEditorServices _services;
    private bool _restart;

    public MusicEditorViewModel(string path, string title, MusicArrangement arrangement, JsonTypeInfo arrangementType, JsonTypeInfo layerType, Action edited, ClipCatalog catalog, MusicEditorServices? services = null, FindContentFiles? files = null, UndoHistory? history = null)
    {
        Path = path;
        Title = title;
        _arrangement = arrangement;
        _hold = edited;
        _layerType = layerType;
        _cueType = arrangementType.Options.GetTypeInfo(typeof(MusicCue));
        _files = files;
        _services = services ?? new MusicEditorServices();
        Catalog = catalog;
        DockHeight = _services.DockHeight();
        Settings = new DataObjectViewModel("Arrangement", arrangement, arrangementType, Edited, files, ["layers", "cues", "markers", "shots", "tempo", "beatsPerBar", "phraseBars"]) { Icon = "Music" };
        Arrangement = new ArrangementTimeline(arrangement, catalog);
        Edits = new ArrangementEdits(Arrangement, EditedOnTimeline, history, this);
        Arrangement.Timeline.Editor = Edits;
        Arrangement.Timeline.SelectionChanged += FollowSelection;
        Layers = [];
        foreach (MusicLayer layer in arrangement.Layers)
        {
            Layers.Add(MakeLayer(layer));
        }

        Mixer = new MusicMixerViewModel(Layers, _services, () => _arrangement.Bus);
        CueBar = new CueBarViewModel(arrangement, Trigger, Ask);
        Transport = new MusicTransportViewModel(path, arrangement, Arrangement.Timeline, _services, Mixer, ShowPlaying);
        SoundList = new SoundListViewModel(arrangement, catalog, _services);
        SelectedLayer = Layers.FirstOrDefault();
        Refresh();
    }

    public string Title { get; }

    public string Path { get; }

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

    public ObservableCollection<MusicLayerViewModel> Layers { get; }

    /// <summary>The lanes' headers from the top: each layer's, then its fills' under it.</summary>
    public ObservableCollection<MusicLaneRow> Rows { get; } = [];

    /// <summary>Shows the prompts of an edit that asks first, such as deleting a cue that holds clips; set by the view.</summary>
    public IArrangementPrompts? Prompts { get; set; }

    [ObservableProperty]
    public partial MusicLayerViewModel? SelectedLayer { get; set; }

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

    public decimal Tempo
    {
        get => (decimal)_arrangement.Tempo;
        set
        {
            _arrangement.Tempo = (float)Math.Clamp(value, 0, 400);
            Edited();
        }
    }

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

    public bool HasLayers => Layers.Count > 0;

    /// <summary>The words beside the arrangement's name over the lanes' headers.</summary>
    public string HeaderNote => HasGrid ? "drag to add a cue" : "hours of the day";

    /// <summary>Where the selected layer is, under its name in the panel: "Street / layer 1".</summary>
    public string SelectedPlace
    {
        get
        {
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

    /// <summary>Runs the preview a step; an edit made while playing is heard from the next step on.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (_restart)
        {
            _restart = false;
            Transport.Restart();
        }

        Transport.Tick(elapsed);
    }

    /// <summary>Lays every part out again after the arrangement changed.</summary>
    public void Refresh()
    {
        Catalog.Forget();
        Arrangement.Refresh();
        RefreshParts();
    }

    /// <summary>Presses the cue of a number key while the lanes have focus; false when there is none.</summary>
    public bool PressKey(int number) => CueBar.PressKey(number);

    /// <summary>Drops a sound on the lanes: on a layer's lane a clip, on a fills lane a fill, below them a new layer named after it.</summary>
    public void DropSound(string file, TimelineLane? lane, double time)
    {
        switch (lane?.Source)
        {
            case MusicLayer layer:
                Edits.DropClip(layer, file, time);
                Select(layer);
                break;
            case LayerFills fills:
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

    /// <summary>Puts a sound on the selected layer at the cursor, or on a new layer when none is selected.</summary>
    public void DropOnSelected(string file)
    {
        TimelineLane? lane = Timeline.Lanes.FirstOrDefault(each => SelectedLayer is { } selected && each.Source == selected.Layer);
        DropSound(file, lane, Timeline.Cursor);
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
    public void ImportAndDrop(IReadOnlyList<string> files, TimelineLane? lane, double time)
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
            DropSound(imported[index], target, time);
        }
    }

    public void OpenFile(string path) => _services.Open?.Invoke(path);

    /// <summary>Picks a layer by its header and shows it in the Layer tab.</summary>
    public void SelectLayer(MusicLayerViewModel layer)
    {
        SelectedLayer = layer;
        SideTab = 0;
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

    private void MoveLayer(int by)
    {
        if (SelectedLayer is not { } selected)
        {
            return;
        }

        int index = Layers.IndexOf(selected);
        int target = index + by;
        if (target < 0 || target >= Layers.Count)
        {
            return;
        }

        Layers.Move(index, target);
        _arrangement.Layers.RemoveAt(index);
        _arrangement.Layers.Insert(target, selected.Layer);
        Edited();
    }

    private MusicLayerViewModel MakeLayer(MusicLayer layer)
    {
        MusicLayerViewModel model = new(layer, _layerType, Edited, _files, () => _arrangement.Tempo, () => _arrangement.Bus, _hold);
        model.MixChanged += changed => Mixer.PushLayer(changed);
        return model;
    }

    private void Trigger(MusicCue cue) => Transport.Trigger(cue);

    private void Ask(MusicLayer layer, bool on) => Transport.Ask(layer, on);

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
        OnPropertyChanged(nameof(HasLayers));
        OnPropertyChanged(nameof(HeaderNote));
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
            if (row.Lane.Source is MusicLayer own)
            {
                layer = Layers.FirstOrDefault(each => each.Layer == own);
            }

            Rows.Add(new MusicLaneRow(row.Lane, layer, row.Depth > 0));
        }

        MarkSelectedLane();
    }

    private void MarkSelectedLane()
    {
        foreach (MusicLaneRow row in Rows)
        {
            bool selected = row.Layer is not null && row.Layer == SelectedLayer;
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

    partial void OnDockHeightChanged(double value) => _services.SetDockHeight?.Invoke(value);

    public void Dispose() => Transport.Close();
}
