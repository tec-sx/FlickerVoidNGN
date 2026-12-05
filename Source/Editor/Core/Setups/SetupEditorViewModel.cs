using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Editor.Core.Setups.Graphs;
using FlickerVoid.Editor.Core.Setups.Live;
using FlickerVoid.Editor.Core.Setups.Motions;
using FlickerVoid.Engine.Animation;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Logic;
using FlickerVoid.Engine.Animation.Timelines;
using FlickerVoid.Engine.Runtime.Data;

namespace FlickerVoid.Editor.Core.Setups;

/// <summary>
/// The setup editor (boards 10 to 13), a setup file (<c>.fvanim</c>) opened in place: its States, Pose graph, Timelines and Motion map
/// views, the inspector of what is selected in the view shown, the Setup tab of the file's own values, and the Parameters dock. Each
/// edit changes <paramref name="setup"/> in place and is reported to <paramref name="edited"/>, which keeps the file unsaved.
/// </summary>
public sealed partial class SetupEditorViewModel : ObservableObject
{
    private static readonly string[] s_skeletons = [".fvskeleton"];

    private readonly PoseGraphFile _setup;
    private readonly Action _edited;
    private readonly Action<string> _status = static _ => { };

    /// <param name="path">The setup file's path in the content.</param>
    /// <param name="setup">The setup file, edited in place.</param>
    /// <param name="edited">Told after each edit.</param>
    /// <param name="maps">The motion maps the setup previews with, edited in place and kept unsaved.</param>
    /// <param name="files">The content's files of the given extensions, for the file pickers.</param>
    /// <param name="characters">The level's characters, which play the setup live; none in tests of the views alone.</param>
    /// <param name="status">Shows a line in the editor's status bar.</param>
    /// <param name="askedInCode">The code files naming a motion.</param>
    /// <param name="describe">A played file's length and looping.</param>
    /// <param name="types">The data types the setup's nodes are registered in; the animation module's own when none are given.</param>
    /// <param name="assets">The content's animation assets, which the Pose graph view reads blend spaces' axes and skeletons' masks from.</param>
    public SetupEditorViewModel(
        string path,
        PoseGraphFile setup,
        Action edited,
        ISetupMotionMaps? maps = null,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? files = null,
        ILiveCharacters? characters = null,
        Action<string>? status = null,
        Func<string, IReadOnlyList<string>>? askedInCode = null,
        Func<string, string>? describe = null,
        DataTypes? types = null,
        ISetupAssets? assets = null)
    {
        Path = path;
        Title = System.IO.Path.GetFileName(path);
        _setup = setup;
        _edited = edited;
        Action<string> show = status ?? (static _ => { });
        MotionMap = new SetupMotionMapViewModel(path, setup, edited, maps, files, askedInCode, describe, ShowMotionStatus);
        States = new SetupStatesViewModel(setup, edited, () => MotionMap.Stack, files);
        Parameters = new SetupParametersViewModel(setup, edited);
        FindContentFiles? found = files is null ? null : (extensions, _, _) => files(extensions);
        Graph = new SetupGraphViewModel(setup, types ?? CreateTypes(), edited, found, assets);
        Live = new SetupLiveViewModel(path, States, Parameters, characters, show);
        Live.Recorded += () =>
        {
            MotionMap.ShowLive(Live.Shown?.Tags);
            Graph.ShowLive(Live.Shown);
        };
        Live.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SetupLiveViewModel.IsLive))
            {
                Graph.ShowLive(Live.Shown);
            }

            if (e.PropertyName == nameof(SetupLiveViewModel.ShowsPose))
            {
                OnPropertyChanged(nameof(ShowsPreview));
            }
        };
        Graph.WatchedChanged += node => Live.WatchedNode = node;
        Graph.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SetupGraphViewModel.Selected))
            {
                Live.ShowAgain();
            }
        };
        MotionMap.Changed += States.Reload;
        MotionMap.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SetupMotionMapViewModel.SelectedEntry))
            {
                PreviewEntry();
            }
        };
        Func<IReadOnlyList<string>, IReadOnlyList<string>> find = files ?? (static _ => []);
        SkeletonPicker = new AssetPickerViewModel(() => find(s_skeletons), false, ChooseSkeleton) { Current = setup.Skeleton };
        _status = show;
    }

    public string Path { get; }

    public string Title { get; }

    public SetupLiveViewModel Live { get; }

    /// <summary>The level the live characters are found in, named in the pose preview.</summary>
    [ObservableProperty]
    public partial string Place { get; set; } = "";

    public PoseGraphFile Setup => _setup;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStates), nameof(IsPoseGraph), nameof(IsTimelines), nameof(IsMotionMap), nameof(SelectionTab), nameof(SelectionIcon))]
    [NotifyPropertyChangedFor(nameof(ShowsState), nameof(ShowsEntry), nameof(ShowsNode), nameof(ShowsLiveBar), nameof(ShowsPreview))]
    public partial SetupView View { get; set; }

    public bool IsStates
    {
        get => View == SetupView.States;
        set => Show(value, SetupView.States);
    }

    public bool IsPoseGraph
    {
        get => View == SetupView.PoseGraph;
        set => Show(value, SetupView.PoseGraph);
    }

    public bool IsTimelines
    {
        get => View == SetupView.Timelines;
        set => Show(value, SetupView.Timelines);
    }

    public bool IsMotionMap
    {
        get => View == SetupView.MotionMap;
        set => Show(value, SetupView.MotionMap);
    }

    /// <summary>The side column's tab: 0 what is selected in the view shown, 1 the Setup tab of the file's own values.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSetup), nameof(ShowsSelection), nameof(ShowsState), nameof(ShowsEntry), nameof(ShowsNode))]
    public partial int SideTab { get; set; }

    public bool ShowsSetup => SideTab == 1;

    public bool ShowsSelection => SideTab == 0;

    /// <summary>Whether the side column shows the state selected in the States view.</summary>
    public bool ShowsState => ShowsSelection && IsStates;

    /// <summary>Whether the side column shows the entry selected in the Motion map view.</summary>
    public bool ShowsEntry => ShowsSelection && IsMotionMap;

    /// <summary>Whether the side column shows the node selected in the Pose graph view.</summary>
    public bool ShowsNode => ShowsSelection && IsPoseGraph;

    /// <summary>Whether the pose preview shows in the corner: while it has a pose, but for the Pose graph view, which pins poses on its wires.</summary>
    public bool ShowsPreview => Live.ShowsPose && !IsPoseGraph;

    /// <summary>Whether the live character's bar shows at the top right; the Motion map view has its own preview bar there.</summary>
    public bool ShowsLiveBar => !IsMotionMap;

    /// <summary>The name of the side column's first tab, for what the view shown selects.</summary>
    public string SelectionTab => View switch
    {
        SetupView.PoseGraph => "Node",
        SetupView.Timelines => "Clip",
        SetupView.MotionMap => "Entry",
        _ => "State",
    };

    /// <summary>The icon of the side column's first tab.</summary>
    public string SelectionIcon => View switch
    {
        SetupView.PoseGraph => "Network",
        SetupView.Timelines => "Film",
        SetupView.MotionMap => "Data",
        _ => "Play",
    };

    /// <summary>The skeleton file the setup's poses are of, picked from the content's skeletons.</summary>
    public AssetPickerViewModel SkeletonPicker { get; }

    public SetupStatesViewModel States { get; }

    public SetupParametersViewModel Parameters { get; }

    public SetupMotionMapViewModel MotionMap { get; }

    public SetupGraphViewModel Graph { get; }

    /// <summary>The skeleton file the setup's poses are of.</summary>
    public string Skeleton
    {
        get => _setup.Skeleton;
        set
        {
            if (_setup.Skeleton != value)
            {
                _setup.Skeleton = value;
                OnPropertyChanged();
                _edited();
            }
        }
    }

    public IReadOnlyList<string> Scopes => [.. _setup.Scopes];

    /// <summary>Adds a scope the machines and the pose graph may play into, unless the setup has it.</summary>
    public void AddScope(string scope)
    {
        string name = scope.Trim();
        if (name.Length == 0 || _setup.Scopes.Contains(name))
        {
            return;
        }

        _setup.Scopes.Add(name);
        OnPropertyChanged(nameof(Scopes));
        _edited();
    }

    public void RemoveScope(string scope)
    {
        if (_setup.Scopes.Remove(scope))
        {
            OnPropertyChanged(nameof(Scopes));
            _edited();
        }
    }

    /// <summary>Reads the file again after a change made elsewhere, such as an undo.</summary>
    public void Reload()
    {
        MotionMap.Reload();
        States.Reload();
        Graph.Reload();
        Parameters.Reload();
        OnPropertyChanged(nameof(Skeleton));
        OnPropertyChanged(nameof(Scopes));
    }

    [RelayCommand]
    public void ShowView(SetupView view) => View = view;

    /// <summary>Opens the motion map at the variation of the selected state's motion.</summary>
    public void ShowVariation(string name)
    {
        View = SetupView.MotionMap;
        MotionMap.Select(SelectedMotion, name);
    }

    /// <summary>Adds a variation of the selected state's motion in the motion map, and opens it there.</summary>
    public void AddVariation()
    {
        View = SetupView.MotionMap;
        MotionMap.AddEntry(SelectedMotion);
    }

    /// <summary>The motion of the state selected in the States view; empty when none is or it plays a file straight.</summary>
    private string SelectedMotion
    {
        get
        {
            if (States.SelectedState is not { } state || state.State.Plays.Length > 0)
            {
                return "";
            }

            return state.State.Motion.Length == 0 ? state.Name : state.State.Motion;
        }
    }

    partial void OnViewChanged(SetupView value)
    {
        PreviewEntry();
        Live.InspectsGraph = IsPoseGraph;
        Live.Describe = IsPoseGraph ? Graph.Describe : null;
        Live.ShowAgain();
    }

    private static DataTypes CreateTypes()
    {
        DataTypes types = new();
        types.AddPoseGraphTypes();
        return types;
    }

    /// <summary>Previews the Motion map's selected entry in the pose preview while that view shows; else previews nothing.</summary>
    private void PreviewEntry()
    {
        if (!IsMotionMap || MotionMap.SelectedEntry is not { } row)
        {
            Live.PreviewPlayed("", "", "");
            return;
        }

        string played = FindPlayed(row.Entry);
        Live.PreviewPlayed(row.Name, played, _setup.Skeleton);
    }

    /// <summary>The file an entry plays, or the first clip its timeline plays.</summary>
    private string FindPlayed(MotionEntry entry)
    {
        if (entry.Timeline.Length == 0)
        {
            return entry.Plays;
        }

        if (!_setup.Timelines.TryGetValue(entry.Timeline, out TimelineFile? timeline))
        {
            return "";
        }

        IEnumerable<PlayClip> clips = timeline.Lanes.SelectMany(static lane => lane.Clips).OfType<PlayClip>();
        return clips.FirstOrDefault()?.Plays ?? "";
    }

    private void ShowMotionStatus(string text)
    {
        if (IsMotionMap)
        {
            _status(text);
        }
    }

    private void ChooseSkeleton(string? path) => Skeleton = path ?? "";

    private void Show(bool shown, SetupView view)
    {
        if (shown)
        {
            View = view;
        }
    }
}
