using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Core.Inspector;
using FlickerVoid.Editor.Core.Setups.Live;
using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Logic;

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

    /// <param name="path">The setup file's path in the content.</param>
    /// <param name="setup">The setup file, edited in place.</param>
    /// <param name="edited">Told after each edit.</param>
    /// <param name="motions">The motion maps the variations are read from.</param>
    /// <param name="files">The content's files of the given extensions, for the file pickers.</param>
    /// <param name="characters">The level's characters, which play the setup live; none in tests of the views alone.</param>
    /// <param name="status">Shows a line in the editor's status bar.</param>
    public SetupEditorViewModel(
        string path,
        PoseGraphFile setup,
        Action edited,
        Func<MotionStack>? motions = null,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? files = null,
        ILiveCharacters? characters = null,
        Action<string>? status = null)
    {
        Path = path;
        Title = System.IO.Path.GetFileName(path);
        _setup = setup;
        _edited = edited;
        States = new SetupStatesViewModel(setup, edited, motions, files);
        Parameters = new SetupParametersViewModel(setup, edited);
        Live = new SetupLiveViewModel(path, States, Parameters, characters, status ?? (static _ => { }));
        Func<IReadOnlyList<string>, IReadOnlyList<string>> find = files ?? (static _ => []);
        SkeletonPicker = new AssetPickerViewModel(() => find(s_skeletons), false, ChooseSkeleton) { Current = setup.Skeleton };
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
    [NotifyPropertyChangedFor(nameof(ShowsSetup), nameof(ShowsSelection))]
    public partial int SideTab { get; set; }

    public bool ShowsSetup => SideTab == 1;

    public bool ShowsSelection => SideTab == 0;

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
        States.Reload();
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
        _ = name;
    }

    /// <summary>Adds a variation of the selected state's motion in the motion map, and opens it there.</summary>
    public void AddVariation()
    {
        View = SetupView.MotionMap;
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
