using System.Collections.ObjectModel;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// The Timelines view's preview: the level's entity each binding is shown with (its stand-in, kept per timeline apart from the
/// setup), the timeline played on them at the time shown, and what the stage draws (bones, places, the player's last poses as
/// ghosts). It plays only while the view shows.
/// </summary>
public sealed partial class SetupTimelinesViewModel
{
    private readonly Dictionary<string, TimelineChoice> _entities = new(StringComparer.Ordinal);

    /// <summary>The joints of each binding the preview poses as a character, by binding; those of no other binding.</summary>
    private readonly Dictionary<string, IReadOnlyList<string>> _figures = new(StringComparer.Ordinal);
    private IReadOnlyList<string> _limbs = [];

    /// <summary>Whether a shot has told which bindings are characters since the view showed.</summary>
    private bool _figuresKnown;
    private int _revision;

    /// <summary>The bindings of the timeline shown, each with the level's entity it is previewed with.</summary>
    public ObservableCollection<TimelinePreviewBinding> PreviewBindings { get; } = [];

    /// <summary>What the stage draws at the time shown, or null while hidden or when the timeline can't be played.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StanceStands), nameof(StanceShort), nameof(HasOtherSide))]
    public partial TimelineShot? Shot { get; private set; }

    /// <summary>Whether the Timelines view shows; the preview plays only then, and lets go of its copy of the level once it does not.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; set; }

    [ObservableProperty]
    public partial bool ShowsBones { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsPlaces { get; set; } = true;

    [ObservableProperty]
    public partial bool ShowsGhosts { get; set; }

    /// <summary>Whether the player comes to a two-sided target from beyond its face.</summary>
    [ObservableProperty]
    public partial bool OtherSide { get; set; }

    /// <summary>Whether the target shown is used from both sides, so <see cref="OtherSide"/> means something.</summary>
    public bool HasOtherSide => Shot?.HasOtherSide ?? false;

    /// <summary>Plays the timeline on the chosen entities to the time shown, for the stage.</summary>
    public void Refresh()
    {
        if (!IsShown || _preview is null || File is null)
        {
            Shot = null;
            return;
        }

        Dictionary<string, TimelineChoice> entities = new(_entities, StringComparer.Ordinal);
        TimelinePreviewRequest request = new(_path, _setup, _revision, Chosen, entities, (float)Time, SelectedClip, ShowsGhosts) { OtherSide = OtherSide };
        try
        {
            Shot = _preview.Show(request);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            Shot = null;
            StatusChanged?.Invoke($"Can't preview {Chosen}: {exception.Message}");
        }
    }

    partial void OnIsShownChanged(bool value)
    {
        if (value)
        {
            ShowPreviewBindings();
            ShowLanes();
            Refresh();
            return;
        }

        IsPlaying = false;
        _preview?.Close();
        Shot = null;
        _figuresKnown = false;
        _figures.Clear();
        ShowLanes();
    }

    partial void OnShowsGhostsChanged(bool value) => Refresh();

    partial void OnOtherSideChanged(bool value) => Refresh();

    /// <summary>Learns which bindings the shot poses as characters; their joints and the lanes' marks follow when that changes.</summary>
    partial void OnShotChanged(TimelineShot? value)
    {
        if (value is null)
        {
            return;
        }

        Dictionary<string, IReadOnlyList<string>> figures = new(StringComparer.Ordinal);
        IReadOnlyList<string> limbs = [];
        foreach (ShotFigure figure in value.Figures)
        {
            if (figure.IsGhost || figure.Binding.Length == 0)
            {
                continue;
            }

            figures[figure.Binding] = figure.JointNames;
            if (File?.Bindings.FirstOrDefault(binding => binding.Name == figure.Binding)?.Source == TimelineBindingSource.Player)
            {
                limbs = figure.Limbs;
            }
        }

        bool same = figures.Count == _figures.Count && figures.All(pair => _figures.TryGetValue(pair.Key, out IReadOnlyList<string>? joints) && joints.SequenceEqual(pair.Value));
        if (_figuresKnown && same && limbs.SequenceEqual(_limbs))
        {
            return;
        }

        _figuresKnown = true;
        _figures.Clear();
        foreach ((string binding, IReadOnlyList<string> joints) in figures)
        {
            _figures[binding] = joints;
        }

        _limbs = limbs;
        ShowLimbs();
        ShowTargets();
        ShowLanes();
    }

    /// <summary>The level's entity a binding is shown with, or null.</summary>
    private TimelineChoice? PreviewEntity(string binding) => _entities.GetValueOrDefault(binding);

    /// <summary>Lists the bindings with the entities that fit them, each with the one kept for it while it still fits, else the first.</summary>
    private void ShowPreviewBindings()
    {
        PreviewBindings.Clear();
        _entities.Clear();
        if (File is not { } file)
        {
            return;
        }

        foreach (TimelineBinding binding in file.Bindings)
        {
            IReadOnlyList<TimelineChoice> choices = _preview?.FindChoices(_path, binding) ?? [];
            TimelineChoice? chosen = Pick(binding, choices);
            if (chosen is not null)
            {
                _entities[binding.Name] = chosen;
            }

            string icon = TimelineLabels.Icon(binding.Source);
            bool isFixed = binding.Source == TimelineBindingSource.Named;
            PreviewBindings.Add(new TimelinePreviewBinding(binding.Name, icon, choices, chosen, isFixed, HandlePreviewChosen));
        }
    }

    /// <summary>The stand-in kept for the binding of the timeline shown when it is among the choices, else the first.</summary>
    private TimelineChoice? Pick(TimelineBinding binding, IReadOnlyList<TimelineChoice> choices)
    {
        TimelineChoice? kept = _standIns.Get(_path, Chosen, binding.Name);
        if (kept is not null && choices.Contains(kept))
        {
            return kept;
        }

        return choices.FirstOrDefault();
    }

    private void HandlePreviewChosen(TimelinePreviewBinding binding)
    {
        if (binding.Chosen is not { } chosen)
        {
            return;
        }

        _entities[binding.Name] = chosen;
        _standIns.Set(_path, Chosen, binding.Name, chosen);
        ShowTargets();
        ShowLanes();
        OnPropertyChanged(nameof(Target));
        Refresh();
    }
}
