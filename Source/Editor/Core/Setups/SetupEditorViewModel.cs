using CommunityToolkit.Mvvm.ComponentModel;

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
    private readonly PoseGraphFile _setup;
    private readonly Action _edited;

    public SetupEditorViewModel(
        string title,
        PoseGraphFile setup,
        Action edited,
        Func<MotionStack>? motions = null,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? files = null)
    {
        Title = title;
        _setup = setup;
        _edited = edited;
        States = new SetupStatesViewModel(setup, edited, motions, files);
        Parameters = new SetupParametersViewModel(setup, edited);
    }

    public string Title { get; }

    public PoseGraphFile Setup => _setup;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStates), nameof(IsPoseGraph), nameof(IsTimelines), nameof(IsMotionMap))]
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

    /// <summary>Whether the side column shows the Setup tab, the file's own values, rather than what is selected.</summary>
    [ObservableProperty]
    public partial bool ShowsSetup { get; set; }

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

    public IReadOnlyList<string> Scopes => _setup.Scopes;

    /// <summary>Reads the file again after a change made elsewhere, such as an undo.</summary>
    public void Reload()
    {
        States.Reload();
        Parameters.Reload();
        OnPropertyChanged(nameof(Skeleton));
        OnPropertyChanged(nameof(Scopes));
    }

    private void Show(bool shown, SetupView view)
    {
        if (shown)
        {
            View = view;
        }
    }
}
