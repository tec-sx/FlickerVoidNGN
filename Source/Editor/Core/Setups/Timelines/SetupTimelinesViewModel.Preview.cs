using System.Collections.ObjectModel;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// The Timelines view's preview: the level's entity each binding is shown with, the timeline played on them at the time shown,
/// and what the stage draws (bones, places, the actor's last poses as ghosts). It plays only while the view shows.
/// </summary>
public sealed partial class SetupTimelinesViewModel
{
    private readonly Dictionary<string, string> _entities = new(StringComparer.Ordinal);
    private int _revision;

    /// <summary>The bindings of the timeline shown, each with the level's entity it is previewed with.</summary>
    public ObservableCollection<TimelinePreviewBinding> PreviewBindings { get; } = [];

    /// <summary>What the stage draws at the time shown, or null while hidden or when the timeline can't be played.</summary>
    [ObservableProperty]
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

    /// <summary>Plays the timeline on the chosen entities to the time shown, for the stage.</summary>
    public void Refresh()
    {
        if (!IsShown || _preview is null || File is null)
        {
            Shot = null;
            return;
        }

        Dictionary<string, string> entities = new(_entities, StringComparer.Ordinal);
        TimelinePreviewRequest request = new(_path, _setup, _revision, Chosen, entities, (float)Time, SelectedClip, ShowsGhosts);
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
    }

    partial void OnShowsGhostsChanged(bool value) => Refresh();

    /// <summary>The level's entity a binding is shown with, or empty.</summary>
    private string PreviewEntity(string binding) => _entities.GetValueOrDefault(binding) ?? "";

    /// <summary>Lists the bindings with the entities that fit them, each keeping its entity while it still fits.</summary>
    private void ShowPreviewBindings()
    {
        PreviewBindings.Clear();
        if (File is not { } file)
        {
            return;
        }

        foreach (TimelineBinding binding in file.Bindings)
        {
            IReadOnlyList<string> choices = FindChoices(binding);
            string chosen = Pick(binding, choices);
            _entities[binding.Name] = chosen;
            string icon = TimelineLabels.Icon(binding.Source);
            PreviewBindings.Add(new TimelinePreviewBinding(binding.Name, icon, choices, chosen, HandlePreviewChosen));
        }
    }

    private IReadOnlyList<string> FindChoices(TimelineBinding binding)
    {
        if (binding.Source == TimelineBindingSource.Named)
        {
            return binding.Entity.Length > 0 ? [binding.Entity] : [];
        }

        return _preview?.FindChoices(_path, binding.Source) ?? [];
    }

    /// <summary>The entity kept for the binding, else the first whose name holds the binding's (<c>Cellar Door</c> for <c>Door</c>), else the first.</summary>
    private string Pick(TimelineBinding binding, IReadOnlyList<string> choices)
    {
        if (_entities.TryGetValue(binding.Name, out string? kept) && choices.Contains(kept))
        {
            return kept;
        }

        string? named = choices.FirstOrDefault(choice => choice.Contains(binding.Name, StringComparison.OrdinalIgnoreCase));
        return named ?? choices.FirstOrDefault() ?? "";
    }

    private void HandlePreviewChosen(TimelinePreviewBinding binding)
    {
        _entities[binding.Name] = binding.Chosen ?? "";
        foreach (TimelineHeaderRow row in Rows.Where(row => row.IsBinding && row.Binding == binding.Name))
        {
            row.Note = PreviewEntity(binding.Name);
        }

        ShowTargets();
        OnPropertyChanged(nameof(Target));
        Refresh();
    }
}
