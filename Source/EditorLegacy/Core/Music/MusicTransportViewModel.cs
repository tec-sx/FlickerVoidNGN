using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Music.Arrangements;
using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Devices;
using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// The music editor's transport over the engine's own sequencer: play loops the cue under the cursor (or plays through to the first
/// cue), a seek or a trigger picks the cue, a layer toggle asks for its tag, and each tick moves the playhead and reports the cue
/// heard and the one queued. An arrangement without a tempo plays the hours of the day at the chosen pace.
/// </summary>
public sealed partial class MusicTransportViewModel : ObservableObject, ITransport
{
    /// <summary>The least step back of the playhead between ticks taken for a wrap of the loop, in bars.</summary>
    public const double WrapJump = 0.25;

    private readonly string _path;
    private readonly MusicArrangement _arrangement;
    private readonly TimelineViewModel _timeline;
    private readonly MusicEditorServices _services;
    private readonly MusicMixerViewModel _mixer;
    private readonly Action<CuePlayState> _show;
    private readonly ShotPlayback _shots;
    private readonly HashSet<MusicLayer> _asked = [];
    private readonly HashSet<Tag> _tags = [];
    private MusicPreview? _preview;
    private AudioReadout? _readout;
    private int _readoutFrames;
    private TimeSpan _paused;
    private CuePlayState _state = CuePlayState.Stopped;

    /// <summary>Where the music was started or sought to, until it is heard there: the sequencer counts bar 1 before it starts.</summary>
    private double? _startingAt;
    private double _lastBar = double.NaN;

    public MusicTransportViewModel(string path, MusicArrangement arrangement, TimelineViewModel timeline, MusicEditorServices services, MusicMixerViewModel mixer, Action<CuePlayState> show, ShotPlayback shots)
    {
        _shots = shots;
        _path = path;
        _arrangement = arrangement;
        _timeline = timeline;
        _services = services;
        _mixer = mixer;
        _show = show;
        DayPace = DayPaces[0];
        _timeline.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(TimelineViewModel.Cursor) or nameof(TimelineViewModel.Playhead))
            {
                OnPropertyChanged(nameof(PositionText));
                OnPropertyChanged(nameof(TimeText));
            }

            if (e.PropertyName == nameof(TimelineViewModel.Cursor))
            {
                FollowCursor();
            }
        };
    }

    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    /// <summary>A cue always loops until another is triggered, so the transport shows no loop button.</summary>
    public bool IsLooping { get; set; } = true;

    /// <summary>How fast the day passes while an arrangement without a tempo plays.</summary>
    [ObservableProperty]
    public partial DayPace DayPace { get; set; }

    /// <summary>A note for the status bar after an action, such as why nothing plays.</summary>
    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public IReadOnlyList<DayPace> DayPaces { get; } = [new DayPace("10 s an hour", 0.1), new DayPace("2 s an hour", 0.5), new DayPace("Held", 0)];

    /// <summary>The arrangements the preview keeps on the stack, the one heard first.</summary>
    public ObservableCollection<StackEntryViewModel> StackEntries { get; } = [];

    /// <summary>The Live dock's rows: each layer with whether it sounds and what it plays on or waits for.</summary>
    public ObservableCollection<LiveRowViewModel> LiveRows { get; } = [];

    public bool IsHours => _arrangement.Tempo <= 0;

    /// <summary>Where the music is: the playhead while playing, else the cursor.</summary>
    public double Position => IsPlaying && !double.IsNaN(_timeline.Playhead) ? _timeline.Playhead : _timeline.Cursor;

    public string PositionText => _timeline.Scale.Format(Position);

    /// <summary>The position as minutes and seconds from the first bar; the hour when the arrangement has no tempo.</summary>
    public string TimeText
    {
        get
        {
            if (IsHours)
            {
                return _timeline.Scale.Format(Position);
            }

            double seconds = Position * BarSeconds;
            int minutes = (int)(seconds / 60);
            double rest = seconds - (minutes * 60);
            return string.Create(CultureInfo.InvariantCulture, $"{minutes}:{rest:00.0}");
        }
    }

    /// <summary>Whether an edit made while playing waits for the loop to come round before it is heard.</summary>
    [ObservableProperty]
    public partial bool IsEditWaiting { get; private set; }

    public double BarSeconds => _arrangement.Tempo > 0 ? 60.0 / _arrangement.Tempo * _arrangement.BeatsPerBar : 0;

    /// <summary>What the music does now, beside the zoom buttons: "looping Street · bar 5 of 8".</summary>
    public string LoopText
    {
        get
        {
            if (!IsPlaying || IsHours)
            {
                return string.Empty;
            }

            MusicCue? cue = _arrangement.Cues.FirstOrDefault(each => string.Equals(each.Name, _state.Live, StringComparison.OrdinalIgnoreCase));
            int bar = (int)Math.Floor(Position) + 1;
            string text;
            if (cue is null)
            {
                text = $"playing through · bar {bar}";
            }
            else
            {
                int bars = Math.Max((int)Math.Ceiling(cue.Bars), 1);
                int inside = Math.Clamp(bar - (int)cue.Bar + 1, 1, bars);
                text = $"looping {cue.Name} · bar {inside} of {bars}";
            }

            if (IsEditWaiting)
            {
                text += " · the edit comes in on the next pass";
            }

            return text;
        }
    }

    /// <summary>The frames the sound device takes at a time while the editor plays.</summary>
    public int BufferFrames
    {
        get => _services.BufferFrames();
        set
        {
            if (value <= 0 || value == _services.BufferFrames())
            {
                return;
            }

            _services.SetBufferFrames?.Invoke(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(BufferText));
        }
    }

    public IReadOnlyList<int> BufferOptions => MusicPreview.BufferOptions;

    /// <summary>How late the buffer makes the sound, in milliseconds.</summary>
    public string BufferText
    {
        get
        {
            double milliseconds = Math.Round(BufferFrames * 1000.0 / AudioFormat.SampleRate);
            return $"{milliseconds:0} ms";
        }
    }

    /// <summary>How the sound keeps up, once a second: the mixer's share of the audio thread, late calls since Play, the limiter.</summary>
    public string AudioText => _readout?.Text ?? string.Empty;

    /// <summary>The readout in sentences, with the longest wait against the buffer and the runtime's pauses.</summary>
    public string AudioTip => _readout?.Tip ?? string.Empty;

    /// <summary>Why nothing is heard, from the preview; empty when all is well.</summary>
    public string Problem => _preview?.Problem ?? string.Empty;

    public CuePlayState State => _state;

    void ITransport.TogglePlay() => TogglePlay();

    /// <summary>Plays from the cursor, looping the cue under it; playing, it pauses.</summary>
    [RelayCommand]
    public void TogglePlay()
    {
        if (IsPlaying)
        {
            Pause();
            return;
        }

        Play();
    }

    [RelayCommand]
    public void Pause()
    {
        if (!IsPlaying)
        {
            return;
        }

        _timeline.Cursor = Position;
        _preview?.Music.StopNow(_arrangement.Bus);
        IsPlaying = false;
        IsEditWaiting = false;
        _lastBar = double.NaN;
        _shots.Clear();
        _timeline.Playhead = double.NaN;
        Show(CuePlayState.Stopped);
        RefreshLive();
    }

    /// <summary>Stops; stopped already, it goes back to the start.</summary>
    [RelayCommand]
    public void Stop()
    {
        if (IsPlaying)
        {
            Pause();
            return;
        }

        _timeline.Cursor = 0;
    }

    /// <summary>Plays a cue: playing, it is queued as the game queues it; stopped, the music starts at the cue's first bar.</summary>
    public void Trigger(MusicCue cue)
    {
        if (!IsPlaying)
        {
            _timeline.Cursor = cue.Bar - 1;
            Play();
            return;
        }

        _preview?.Music.PickCue(cue.Name, _arrangement.Bus);
    }

    /// <summary>Asks for a layer played on request, by its first tag, as a music area would; false lets it go.</summary>
    public void Ask(MusicLayer layer, bool on)
    {
        if (on)
        {
            _asked.Add(layer);
        }
        else
        {
            _asked.Remove(layer);
        }

        RefreshLive();
        if (_preview is null || layer.Triggers.Count == 0)
        {
            return;
        }

        Tag tag = layer.Triggers[0];
        if (on)
        {
            _preview.Music.Ask(tag);
        }
        else
        {
            _preview.Music.Release(tag);
        }
    }

    /// <summary>Asks for a tag in the preview, as a level's area or script would, or lets it go.</summary>
    public void AskTag(Tag tag, bool on)
    {
        if (on)
        {
            _tags.Add(tag);
        }
        else
        {
            _tags.Remove(tag);
        }

        if (_preview is null)
        {
            return;
        }

        if (on)
        {
            _preview.Music.Ask(tag);
        }
        else
        {
            _preview.Music.Release(tag);
        }

        if (_arrangement.Cues.Any(cue => cue.IsAskedBy(tag)))
        {
            _preview.Music.PickCue(null, _arrangement.Bus);
        }
    }

    /// <summary>Whether a tag asked for here triggers a cue, so the asks pick the cue heard, as in the game, and not the playhead.</summary>
    private bool AsksPickTheCue => _tags.Any(tag => _arrangement.Cues.Any(cue => cue.IsAskedBy(tag)));

    /// <summary>Holds the cue the playhead stands in, unless the asks pick the cue.</summary>
    private void PickCueAt(string? cue)
    {
        string? picked = AsksPickTheCue ? null : cue;
        _preview?.Music.PickCue(picked, _arrangement.Bus);
    }

    /// <summary>The units of the timeline a time passes while playing: bars, or hours of the day at its pace without a tempo; 0 stopped.</summary>
    public double UnitsIn(TimeSpan elapsed)
    {
        if (!IsPlaying)
        {
            return 0;
        }

        if (IsHours)
        {
            return elapsed.TotalSeconds * DayPace.HoursPerSecond;
        }

        return BarSeconds > 0 ? elapsed.TotalSeconds / BarSeconds : 0;
    }

    /// <summary>Triggers a shot layer while the music plays, queuing its next block; stopped, nothing plays it here.</summary>
    public void FireShot(MusicShot shot)
    {
        if (IsPlaying)
        {
            _preview?.Music.PlayShot(shot.Name);
        }
    }

    /// <summary>
    /// Hears an edit made while playing from the loop's next pass, or once the music crosses into another cue, so the bars playing
    /// are not cut; an ambience, which has no passes, starts again at once.
    /// </summary>
    public void RestartOnNextPass()
    {
        if (!IsPlaying || _preview is null)
        {
            return;
        }

        if (IsHours)
        {
            Restart();
            return;
        }

        IsEditWaiting = true;
        OnPropertyChanged(nameof(LoopText));
    }

    /// <summary>Starts the music again where it is, as after an edit, so it plays what the arrangement holds now.</summary>
    public void Restart()
    {
        if (!IsPlaying || _preview is null)
        {
            return;
        }

        double position = Position;
        string? live = _state.Live;
        Start(position);
        if (live is not null)
        {
            PickCueAt(live);
        }
    }

    /// <summary>Runs the preview a step and follows it: the playhead, the cues heard and queued, the meters and the readout.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (_preview is null)
        {
            return;
        }

        _preview.Tick(elapsed);
        if (IsPlaying)
        {
            FollowStack();
            if (IsHours)
            {
                RunDay(elapsed);
            }
            else
            {
                FollowMusic();
            }

            RefreshLive();
            foreach (MusicShotEvent shot in _preview.TakeShots())
            {
                _shots.Handle(shot);
            }
        }

        float limit = _mixer.Follow(elapsed, IsPlaying);
        ReadAudio(elapsed, limit);
    }

    /// <summary>Pushes an arrangement of Content over the one playing, as the game does for the hub's song.</summary>
    [RelayCommand]
    private void Push(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        if (!IsPlaying)
        {
            Play();
        }

        _preview?.Music.Push(path);
    }

    /// <summary>Takes the arrangement on top off the stack; the one below continues where it was held.</summary>
    [RelayCommand]
    private void Pop() => _preview?.Music.Pop(_arrangement.Bus);

    private void Play()
    {
        EnsurePreview();
        if (_preview is null)
        {
            Status = "Nothing can be played here.";
            return;
        }

        IsPlaying = true;
        _readout?.Reset();
        _mixer.ResetHolds();
        Start(_timeline.Cursor);
        if (!IsHours)
        {
            MusicCue? cue = FindCue(_timeline.Cursor);
            PickCueAt(cue?.Name);
        }

        OnPropertyChanged(nameof(LoopText));
    }

    private void Start(double position)
    {
        _preview!.Music.IgnoreConditions = !IsHours;
        if (IsHours)
        {
            _preview.SetHour(position);
            _preview.Music.Preview(_path, _arrangement, 1);
        }
        else
        {
            _preview.Music.Preview(_path, _arrangement, position + 1);
        }

        _timeline.Playhead = position;
        _startingAt = position;
        _mixer.PushLayers();
    }

    private void EnsurePreview()
    {
        if (_preview is not null || _services.Preview is not { } open)
        {
            return;
        }

        _preview = open();
        if (_preview is null)
        {
            return;
        }

        _mixer.Attach(_preview);
        foreach (MusicLayer layer in _asked)
        {
            Ask(layer, true);
        }

        foreach (Tag tag in _tags)
        {
            _preview.Music.Ask(tag);
        }

        OnPropertyChanged(nameof(Problem));
    }

    /// <summary>A click on the timeline while playing jumps there at once, without fills, and loops the cue it fell in.</summary>
    private void FollowCursor()
    {
        if (!IsPlaying || _preview is null)
        {
            return;
        }

        double cursor = _timeline.Cursor;
        if (Math.Abs(cursor - Position) < 1e-9)
        {
            return;
        }

        _timeline.Playhead = cursor;
        if (IsHours)
        {
            _preview.SetHour(cursor);
            return;
        }

        _preview.Music.Seek(cursor + 1, _arrangement.Bus);
        _startingAt = cursor;
        MusicCue? cue = FindCue(cursor);
        PickCueAt(cue?.Name);
    }

    private MusicCue? FindCue(double time)
    {
        foreach (MusicCue cue in _arrangement.Cues)
        {
            double start = cue.Bar - 1;
            if (time >= start && time < start + cue.Bars)
            {
                return cue;
            }
        }

        return null;
    }

    private void FollowMusic()
    {
        MusicSystem music = _preview!.Music;
        IReadOnlyList<MusicStackEntry> stack = music.GetStack(_arrangement.Bus);
        MusicStackEntry? own = null;
        foreach (MusicStackEntry entry in stack)
        {
            if (entry.Arrangement == _path)
            {
                own = entry;
            }
        }

        if (own is not { } found)
        {
            Pause();
            return;
        }

        double bar = found.Bar - 1;
        if (_startingAt is { } starting && bar >= starting - 1e-6 && bar < starting + 1)
        {
            _startingAt = null;
        }

        if (_startingAt is null && bar >= 0)
        {
            _timeline.Playhead = bar;
            if (IsEditWaiting && HasComeRound(bar))
            {
                IsEditWaiting = false;
                Restart();
            }

            _lastBar = bar;
        }

        bool heard = stack.Count > 0 && stack[0].Arrangement == _path;
        if (heard)
        {
            string? live = music.GetCue(_arrangement.Bus);
            string? queued = music.GetQueuedCue(_arrangement.Bus);
            double bars = music.GetBarsToChange(_arrangement.Bus);
            Show(new CuePlayState(live, queued, bars));
        }

        OnPropertyChanged(nameof(LoopText));
    }

    /// <summary>Whether the music went round its loop or into another cue since the last step; what is heard runs a little ahead, so a small step back is none.</summary>
    private bool HasComeRound(double bar)
    {
        if (double.IsNaN(_lastBar))
        {
            return false;
        }

        if (bar < _lastBar - WrapJump)
        {
            return true;
        }

        MusicCue? before = FindCue(_lastBar);
        MusicCue? now = FindCue(bar);
        return before != now;
    }

    private void Show(CuePlayState state)
    {
        if (state == _state)
        {
            return;
        }

        _state = state;
        _show(state);
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(LoopText));
    }

    private void FollowStack()
    {
        IReadOnlyList<MusicStackEntry> stack = _preview!.Music.GetStack(_arrangement.Bus);
        bool same = stack.Count == StackEntries.Count && stack.Select(entry => entry.Arrangement).SequenceEqual(StackEntries.Select(entry => entry.Name));
        if (!same)
        {
            StackEntries.Clear();
            foreach (MusicStackEntry entry in stack)
            {
                StackEntries.Add(new StackEntryViewModel(entry.Arrangement));
            }
        }

        for (int index = 0; index < stack.Count; index++)
        {
            MusicStackEntry entry = stack[index];
            StackEntryViewModel row = StackEntries[index];
            row.IsTop = index == 0;
            if (entry.IsHeld)
            {
                row.State = string.Create(CultureInfo.InvariantCulture, $"held at bar {entry.Bar:0.#} · {entry.Layers} layers");
            }
            else
            {
                row.State = string.Create(CultureInfo.InvariantCulture, $"on top · bar {entry.Bar:0.#}");
            }
        }
    }

    /// <summary>Builds the Live dock's rows again: each layer, whether it sounds and what it waits for.</summary>
    public void RefreshLive()
    {
        bool same = LiveRows.Count == _arrangement.Layers.Count && LiveRows.Select(row => row.Name).SequenceEqual(_arrangement.Layers.Select(layer => layer.Name));
        if (!same)
        {
            LiveRows.Clear();
            foreach (MusicLayer layer in _arrangement.Layers)
            {
                LiveRows.Add(new LiveRowViewModel(layer.Name));
            }
        }

        for (int index = 0; index < _arrangement.Layers.Count; index++)
        {
            MusicLayer layer = _arrangement.Layers[index];
            bool on = IsPlaying && _preview?.Music.IsLayerOn(layer.Name, _arrangement.Bus) == true;
            LiveRows[index].IsOn = on;
            LiveRows[index].State = on ? "sounding" : DescribeWait(layer);
        }
    }

    private string DescribeWait(MusicLayer layer)
    {
        if (layer.IsRequested)
        {
            if (_asked.Contains(layer))
            {
                return "asked";
            }

            return "waits to be asked for";
        }

        IReadOnlyList<HourSpan> hours = LayerHours.GetHours(layer.When);
        bool allDay = hours.Count == 1 && hours[0].On == 0 && hours[0].Off >= LayerHours.DayHours;
        if (hours.Count > 0 && !allDay)
        {
            return $"waits for {(int)hours[0].On:00}:00";
        }

        if (IsPlaying)
        {
            return "waits for its cue";
        }

        return "plays in its cues";
    }

    /// <summary>Lets the day pass at the chosen pace, so the hours the layers keep come and go.</summary>
    private void RunDay(TimeSpan elapsed)
    {
        if (DayPace.HoursPerSecond <= 0)
        {
            return;
        }

        double hour = Position + (elapsed.TotalSeconds * DayPace.HoursPerSecond);
        if (hour >= LayerHours.DayHours)
        {
            hour -= LayerHours.DayHours;
        }

        _timeline.Playhead = hour;
        _preview!.SetHour(hour);
    }

    /// <summary>Gathers how the sound kept up into the readout, which changes once a second.</summary>
    private void ReadAudio(TimeSpan elapsed, float limit)
    {
        int buffer = _preview!.DeviceBufferFrames;
        if (buffer == 0)
        {
            return;
        }

        if (_readout is null || _readoutFrames != buffer)
        {
            _readout = new AudioReadout(buffer);
            _readoutFrames = buffer;
        }

        TimeSpan paused = GC.GetTotalPauseDuration();
        TimeSpan collections = paused - _paused;
        _paused = paused;
        AudioTimingReport timing = _preview.TakeTiming();
        if (_readout.Add(timing, collections, limit, elapsed))
        {
            OnPropertyChanged(nameof(AudioText));
            OnPropertyChanged(nameof(AudioTip));
        }
    }

    partial void OnIsPlayingChanged(bool value)
    {
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(TimeText));
        OnPropertyChanged(nameof(LoopText));
    }

    /// <summary>Lets the arrangement's tempo or meter change show in the position.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(IsHours));
        OnPropertyChanged(nameof(BarSeconds));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(TimeText));
        RefreshLive();
    }

    public void Close()
    {
        Pause();
        _preview = null;
    }
}
