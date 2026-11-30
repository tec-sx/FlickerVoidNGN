using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>
/// The bar under the transport: a trigger button per cue (keys 1 to 9) showing which plays, which waits for its bar and in how many
/// bars, a toggle per layer that plays on request, and a button per shot that fires it on its line. Pressing a queued cue again
/// cancels the change by asking for the one heard.
/// </summary>
public sealed partial class CueBarViewModel : ObservableObject
{
    private readonly MusicArrangement _arrangement;
    private readonly Action<MusicCue> _trigger;
    private readonly Action<MusicLayer, bool> _ask;
    private readonly Action<MusicShot> _fire;
    private CuePlayState _state = CuePlayState.Stopped;

    public CueBarViewModel(MusicArrangement arrangement, Action<MusicCue> trigger, Action<MusicLayer, bool> ask, Action<MusicShot> fire)
    {
        _arrangement = arrangement;
        _trigger = trigger;
        _ask = ask;
        _fire = fire;
        Refresh();
    }

    public ObservableCollection<CueButtonViewModel> Cues { get; } = [];

    public ObservableCollection<LayerToggleViewModel> Layers { get; } = [];

    public ObservableCollection<ShotButtonViewModel> Shots { get; } = [];

    public bool HasCues => Cues.Count > 0;

    public bool HasLayers => Layers.Count > 0;

    public bool HasShots => Shots.Count > 0;

    /// <summary>What the bar says without cues.</summary>
    public string EmptyText => "No cues: the arrangement plays through once";

    /// <summary>Builds the buttons again after the arrangement's cues or layers changed, keeping which layers are asked for.</summary>
    public void Refresh()
    {
        HashSet<MusicLayer> asked = [.. Layers.Where(toggle => toggle.IsOn).Select(toggle => toggle.Layer)];
        Cues.Clear();
        for (int index = 0; index < _arrangement.Cues.Count; index++)
        {
            Cues.Add(new CueButtonViewModel(_arrangement.Cues[index], index));
        }

        Layers.Clear();
        for (int index = 0; index < _arrangement.Layers.Count; index++)
        {
            MusicLayer layer = _arrangement.Layers[index];
            if (layer.IsRequested)
            {
                Layers.Add(new LayerToggleViewModel(layer) { IsOn = asked.Contains(layer), ThemeKey = ArrangementTimeline.LayerTint(index) });
            }
        }

        Shots.Clear();
        foreach (MusicShot shot in _arrangement.Shots)
        {
            Shots.Add(new ShotButtonViewModel(shot));
        }

        OnPropertyChanged(nameof(HasCues));
        OnPropertyChanged(nameof(HasLayers));
        OnPropertyChanged(nameof(HasShots));
        Show(_state);
    }

    public void Show(CuePlayState state)
    {
        _state = state;
        foreach (CueButtonViewModel button in Cues)
        {
            if (IsNamed(button.Cue, state.Live))
            {
                button.State = RegionState.Live;
                button.Note = "looping";
            }
            else if (IsNamed(button.Cue, state.Queued))
            {
                button.State = RegionState.Queued;
                string wait = state.DescribeWait();
                button.Note = wait.Length > 0 ? $"queued · {wait}" : "queued";
            }
            else
            {
                button.State = RegionState.Idle;
                button.Note = null;
            }
        }
    }

    /// <summary>Triggers a cue; a queued one pressed again gives way to the cue heard, which cancels the change.</summary>
    [RelayCommand]
    public void Press(CueButtonViewModel button)
    {
        if (button.State == RegionState.Queued && Cues.FirstOrDefault(each => each.State == RegionState.Live) is { } live)
        {
            _trigger(live.Cue);
            return;
        }

        _trigger(button.Cue);
    }

    /// <summary>Presses the cue of a number key, 1 for the first; false when there is none.</summary>
    public bool PressKey(int number)
    {
        if (number < 1 || number > 9 || number > Cues.Count)
        {
            return false;
        }

        Press(Cues[number - 1]);
        return true;
    }

    [RelayCommand]
    public void Toggle(LayerToggleViewModel toggle)
    {
        toggle.IsOn = !toggle.IsOn;
        _ask(toggle.Layer, toggle.IsOn);
    }

    /// <summary>Shows each shot as the Shots lane has it: playing, queued with its wait ("next beat", "in 3 bars"), or idle.</summary>
    public void ShowShots(ShotLaneViewModel lane)
    {
        foreach (ShotButtonViewModel button in Shots)
        {
            ShotPlay play = lane.GetPlay(button.Name);
            button.State = play.State;
            button.Note = Describe(button.Shot, play);
        }
    }

    [RelayCommand]
    public void Fire(ShotButtonViewModel button) => _fire(button.Shot);

    private static string? Describe(MusicShot shot, ShotPlay play)
    {
        switch (play.State)
        {
            case RegionState.Live:
                return "playing";
            case RegionState.Queued when shot.Snap == MusicQuantize.Beat:
                return "queued · next beat";
            case RegionState.Queued:
                CuePlayState wait = new(null, null, play.Wait);
                return $"queued · {wait.DescribeWait()}";
            default:
                return null;
        }
    }

    private static bool IsNamed(MusicCue cue, string? name) => name is not null && string.Equals(cue.Name, name, StringComparison.OrdinalIgnoreCase);
}
