using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Curves;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Core.Environments;

/// <summary>
/// An environment file's curves edited over its day: every value an environment can draw, in its group and shown at the
/// cursor's <see cref="Hour"/>, where editing it writes a key (at the quarter hour, replacing one already there); the selected
/// values' curves in <see cref="Curves"/> and colors in <see cref="ColorTracks"/>; and a clock that plays the hour on. The
/// environment is edited in place and <paramref name="edited"/> follows each change.
/// </summary>
public sealed partial class EnvironmentEditorViewModel : ObservableObject, ITransport
{
    private const float Day = EnvironmentCurves.DayHours;

    /// <summary>The step keys written from the fields snap to: a quarter of an hour.</summary>
    private const float KeyStep = 0.25f;

    /// <summary>Keys nearer each other than this, in hours, are at the same time.</summary>
    private const float SameTime = 1e-3f;

    /// <summary>The headings in the order the dock's tabs show them.</summary>
    private static readonly string[] GroupOrder = ["Sun", "Sky", "Fog", "Weather", "Grade"];

    private readonly EnvironmentCurves _environment;
    private readonly Action _edited;
    private readonly MoodValueSet _atHour = new();
    private readonly Dictionary<string, EnvironmentValueViewModel> _values = [];
    private bool _refreshing;

    public EnvironmentEditorViewModel(string title, EnvironmentCurves environment, Action edited, FindContentFiles? files = null)
    {
        Title = title;
        _environment = environment;
        _edited = edited;
        Timeline = new TimelineViewModel(new HourScale(), Curves.Range.Time) { Cursor = Hour };
        Timeline.PropertyChanged += HandleTimelineChanged;
        Curves.PropertyChanged += HandleActiveTrackChanged;
        environment.Apply(Hour, _atHour);
        List<EnvironmentGroupViewModel> groups = [];
        foreach (string group in GroupOrder)
        {
            List<EnvironmentValueViewModel> values = [];
            foreach (MoodValueInfo value in MoodValueInfo.All)
            {
                if (value.Group != group)
                {
                    continue;
                }

                EnvironmentValueViewModel created = CreateValue(value);
                values.Add(created);
                _values.Add(value.Name, created);
            }

            if (values.Count > 0)
            {
                groups.Add(new EnvironmentGroupViewModel(group, values));
            }
        }

        Groups = groups;
        SelectedGroup = groups.FirstOrDefault();
    }

    /// <summary>The group whose values the dock lists, independent of the visible tracks.</summary>
    [ObservableProperty]
    public partial EnvironmentGroupViewModel? SelectedGroup { get; set; }

    public string Title { get; }

    public IReadOnlyList<EnvironmentGroupViewModel> Groups { get; }

    /// <summary>The selected numbers' curves, overlaid; the last one selected takes the pointer.</summary>
    public CurveEditorViewModel Curves { get; } = new();

    /// <summary>The hours over the curves and strips, sharing their times; its cursor is <see cref="Hour"/>.</summary>
    public TimelineViewModel Timeline { get; }

    /// <summary>The selected colors' curves, each on its gradient strip.</summary>
    public ObservableCollection<ColorTrack> ColorTracks { get; } = [];

    public ObservableCollection<EnvironmentValueViewModel> ShownNumbers { get; } = new ObservableCollection<EnvironmentValueViewModel>();

    /// <summary>The hour of the day the cursor is at, from 0 up to 24.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HourText), nameof(PositionText))]
    public partial float Hour { get; set; } = 12;

    /// <summary>The cursor's hour as a clock shows it.</summary>
    public string HourText
    {
        get
        {
            int minutes = (int)MathF.Round(Hour * 60);
            return $"{minutes / 60 % 24:00}:{minutes % 60:00}";
        }
    }

    [ObservableProperty]
    public partial bool IsPlaying { get; set; }

    /// <summary>The day always goes round.</summary>
    public bool IsLooping
    {
        get => true;
        set { }
    }

    public string PositionText => HourText;

    public string TimeText => string.Empty;

    /// <summary>The hours of the day that pass in a real second while playing.</summary>
    [ObservableProperty]
    public partial float Speed { get; set; } = 1;

    public EnvironmentValueViewModel Find(string name) => _values[name];

    /// <summary>Moves the hour on by the real seconds passed, around the day, while playing.</summary>
    public void Advance(double seconds)
    {
        if (!IsPlaying)
        {
            return;
        }

        float hour = Hour + (float)(seconds * Speed);
        Hour = ((hour % Day) + Day) % Day;
    }

    [RelayCommand]
    public void TogglePlay() => IsPlaying = !IsPlaying;

    public void Stop() => IsPlaying = false;

    /// <summary>Takes a value's curve out of the environment, so what lies under it shows again.</summary>
    public void RemoveCurve(EnvironmentValueViewModel value)
    {
        value.IsSelected = false;
        bool removed = _environment.Remove(value.Name);
        if (!removed)
        {
            return;
        }

        Refresh();
        _edited();
    }

    partial void OnHourChanged(float value)
    {
        Timeline.Cursor = value;
        Refresh();
    }

    private void HandleTimelineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TimelineViewModel.Cursor))
        {
            Hour = (float)Timeline.Cursor;
        }
    }

    private EnvironmentValueViewModel CreateValue(MoodValueInfo value)
    {
        EnvironmentValueViewModel? created = null;
        MoodFieldValue property = new(value, _atHour, () => HandleFieldEdited(created!));
        FieldViewModel field = FieldFactory.Create(property);
        created = new EnvironmentValueViewModel(value, field, HandleSelected)
        {
            IsDrawn = _environment.Draws(value.Name),
        };
        field.Refresh();
        return created;
    }

    private void HandleFieldEdited(EnvironmentValueViewModel value)
    {
        if (_refreshing)
        {
            return;
        }

        float time = MathF.Round(Hour / KeyStep) * KeyStep;
        if (time >= Day)
        {
            time -= Day;
        }

        if (value.IsColor)
        {
            Vector3 written = _atHour.GetColor(value.Info);
            ColorCurve curve = WriteKey(value.Name, time, written);
            ColorTracks.FirstOrDefault(track => track.Name == value.Name)?.Reset(curve);
        }
        else
        {
            float written = _atHour.GetNumber(value.Info);
            Curve curve = WriteKey(value.Name, time, written);
            FindTrack(value.Name)?.Reset(curve);
        }

        Refresh();
        _edited();
    }

    private Curve WriteKey(string name, float time, float value)
    {
        IReadOnlyList<CurveKey> keys = _environment.Numbers.TryGetValue(name, out Curve? existing) ? existing.Keys : [];
        CurveKey key = new() { Time = time, Value = value };
        List<CurveKey> written = [];
        foreach (CurveKey kept in keys)
        {
            if (MathF.Abs(kept.Time - time) < SameTime)
            {
                key.Mode = kept.Mode;
                key.In = kept.In;
                key.Out = kept.Out;
            }
            else
            {
                written.Add(kept);
            }
        }

        written.Add(key);
        Curve curve = new(written);
        _environment.Numbers[name] = curve;
        return curve;
    }

    private ColorCurve WriteKey(string name, float time, Vector3 value)
    {
        IReadOnlyList<ColorKey> keys = _environment.Colors.TryGetValue(name, out ColorCurve? existing) ? existing.Keys : [];
        ColorKey key = new() { Time = time, Color = value };
        List<ColorKey> written = [];
        foreach (ColorKey kept in keys)
        {
            if (MathF.Abs(kept.Time - time) < SameTime)
            {
                key.Mode = kept.Mode;
            }
            else
            {
                written.Add(kept);
            }
        }

        written.Add(key);
        ColorCurve curve = new(written);
        _environment.Colors[name] = curve;
        return curve;
    }

    private CurveTrack? FindTrack(string name) => Curves.Tracks.FirstOrDefault(track => track.Name == name);

    private void HandleSelected(EnvironmentValueViewModel value)
    {
        if (value.IsColor)
        {
            ShowColor(value);
        }
        else
        {
            ShowNumber(value);
        }
    }

    private void HandleActiveTrackChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(CurveEditorViewModel.Active))
        {
            return;
        }

        foreach (EnvironmentValueViewModel value in ShownNumbers)
        {
            value.IsActive = value.Name == Curves.Active?.Name;
        }
    }

    private void ShowNumber(EnvironmentValueViewModel value)
    {
        CurveTrack? shown = FindTrack(value.Name);
        if (!value.IsSelected)
        {
            if (shown is not null)
            {
                Curves.Tracks.Remove(shown);
                ShownNumbers.Remove(value);
                value.IsActive = false;
                value.TrackIndex = EnvironmentValueViewModel.NoTrack;
                for (int i = 0; i < ShownNumbers.Count; i++)
                {
                    ShownNumbers[i].TrackIndex = i;
                }

                if (ReferenceEquals(Curves.Active, shown))
                {
                    Curves.Active = Curves.Tracks.LastOrDefault();
                }
            }

            return;
        }

        if (shown is not null)
        {
            return;
        }

        Curve curve = _environment.Numbers.GetValueOrDefault(value.Name) ?? new Curve();
        CurveTrack track = new(value.Name, curve, edited => HandleCurveCommitted(value.Name, edited), Day);
        Curves.Tracks.Add(track);
        value.TrackIndex = ShownNumbers.Count;
        ShownNumbers.Add(value);
        Curves.Active = track;
    }

    private void ShowColor(EnvironmentValueViewModel value)
    {
        ColorTrack? shown = ColorTracks.FirstOrDefault(track => track.Name == value.Name);
        if (!value.IsSelected)
        {
            if (shown is not null)
            {
                ColorTracks.Remove(shown);
            }

            return;
        }

        if (shown is not null)
        {
            return;
        }

        ColorCurve curve = _environment.Colors.GetValueOrDefault(value.Name) ?? new ColorCurve();
        ColorTrack track = new(value.Name, curve, edited => HandleColorCommitted(value.Name, edited), Day);
        ColorTracks.Add(track);
    }

    private void HandleCurveCommitted(string name, Curve curve)
    {
        _environment.Numbers[name] = curve;
        Refresh();
        _edited();
    }

    private void HandleColorCommitted(string name, ColorCurve curve)
    {
        _environment.Colors[name] = curve;
        Refresh();
        _edited();
    }

    /// <summary>Shows every value as the environment draws it at the hour, over the defaults for those it does not draw.</summary>
    private void Refresh()
    {
        _refreshing = true;
        try
        {
            _atHour.Reset();
            _environment.Apply(Hour, _atHour);
            foreach (EnvironmentValueViewModel value in _values.Values)
            {
                value.IsDrawn = _environment.Draws(value.Name);
                value.Field.Refresh();
            }
        }
        finally
        {
            _refreshing = false;
        }
    }
}
