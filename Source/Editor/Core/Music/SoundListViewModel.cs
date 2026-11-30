using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Music.Arrangements;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Audio.Sounds;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// The lists under the side panel's tabs: the project's sounds to drop on a lane, each with its group and its bars at the
/// arrangement's tempo (or the tempo its length says when that differs), shown all or by a group's pill; and the project's
/// arrangements to push over the one playing; both searched.
/// </summary>
public sealed partial class SoundListViewModel : ObservableObject
{
    /// <summary>How far, as a share of the arrangement's tempo, a file's found tempo may lie before it counts as a stinger, not a loop.</summary>
    private const double StingerShare = 0.2;

    /// <summary>The opacity a playing sound's name fades to just before each beat.</summary>
    private const double PulseLow = 0.55;

    private readonly MusicArrangement _arrangement;
    private readonly ClipCatalog _catalog;
    private readonly MusicEditorServices _services;
    private readonly SoundGroups _groups;
    private IReadOnlyList<string> _selectedPaths = [];
    private SoundItem? _playing;
    private SoundHandle _handle;
    private double _played;
    private double _length;
    private bool _loops;

    public SoundListViewModel(MusicArrangement arrangement, ClipCatalog catalog, MusicEditorServices services, SoundGroups groups)
    {
        _arrangement = arrangement;
        _catalog = catalog;
        _services = services;
        _groups = groups;
        _groups.Changed += Refresh;
        Refresh();
    }

    public ObservableCollection<SoundItem> Sounds { get; } = [];

    /// <summary>All, then a pill for each group, over the Sounds list.</summary>
    public ObservableCollection<GroupPill> Pills { get; } = [];

    /// <summary>The group whose sounds are shown; none shows them all.</summary>
    public Tag Filter { get; private set; }

    /// <summary>The sounds picked in the list, which its menu acts on; set by the view.</summary>
    public IReadOnlyList<string> SelectedPaths
    {
        get => _selectedPaths;
        set
        {
            _selectedPaths = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Hint));
        }
    }

    public ObservableCollection<SoundItem> Arrangements { get; } = [];

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>The tab shown: 0 Sounds, 1 Arrangements.</summary>
    [ObservableProperty]
    public partial int Tab { get; set; }

    /// <summary>What the list can do, under it: how loops are read, or which group is shown and how to pick several.</summary>
    public string Hint
    {
        get
        {
            if (!Filter.IsValid)
            {
                return "Loops exported from your DAW keep their bars and tempo. A loop at another tempo is stretched to the arrangement without changing its pitch.";
            }

            string picked = SelectedPaths.Count > 0 ? $"{SelectedPaths.Count} selected: " : string.Empty;
            return $"Showing the group {SoundGroups.NameOf(Filter)}. {picked}Ctrl or Shift click picks several. Right-click a pill to rename or delete its group.";
        }
    }

    public void Refresh()
    {
        if (Filter.IsValid && !_groups.All.Contains(Filter))
        {
            Filter = Tag.None;
        }

        Sounds.Clear();
        Arrangements.Clear();
        foreach (string path in _groups.SoundsIn(Filter))
        {
            if (Matches(path))
            {
                Tag group = _groups.GroupOf(path);
                string name = group.IsValid ? SoundGroups.NameOf(group) : string.Empty;
                Sounds.Add(new SoundItem(path, Describe) { Group = name, TintKey = FindTint(group) });
            }
        }

        RefreshPills();

        foreach (string path in _services.Cues())
        {
            if (Matches(path))
            {
                Arrangements.Add(new SoundItem(path, DescribeArrangement));
            }
        }
    }

    /// <summary>Shows a group's sounds, or all of them for the All pill.</summary>
    public void ShowGroup(GroupPill pill)
    {
        Filter = pill.Group;
        Refresh();
        OnPropertyChanged(nameof(Filter));
        OnPropertyChanged(nameof(Hint));
    }

    /// <summary>The groups of the Set group menu for the sounds picked, each ticked, dashed or not, with how many of them it holds.</summary>
    public IReadOnlyList<GroupMenuItem> MenuFor(IReadOnlyCollection<string> paths)
    {
        List<GroupMenuItem> items = [];
        foreach (Tag group in _groups.All)
        {
            GroupTick tick = _groups.TickOf(paths, group);
            int inGroup = paths.Count(path => _groups.GroupOf(path) == group);
            string note = string.Empty;
            if (tick == GroupTick.All && paths.Count > 1)
            {
                note = $"all {paths.Count}";
            }
            else if (tick == GroupTick.Some)
            {
                note = $"{inGroup} of {paths.Count}";
            }

            items.Add(new GroupMenuItem(group, SoundGroups.NameOf(group), tick, note));
        }

        return items;
    }

    /// <summary>The tempo a file would have if it were a whole number of the arrangement's bars long.</summary>
    public double FoundTempo(ClipInfo info)
    {
        double barSeconds = BarSeconds;
        double bars = Math.Max(1, Math.Round(info.Seconds / barSeconds));
        return bars * _arrangement.BeatsPerBar * 60 / info.Seconds;
    }

    private double BarSeconds => _arrangement.Tempo > 0 ? 60.0 / _arrangement.Tempo * _arrangement.BeatsPerBar : 1;

    partial void OnSearchChanged(string value) => Refresh();

    /// <summary>The colour of the first layer that picks its clips or fills from a group, so a sound shows whose it is.</summary>
    private string FindTint(Tag group)
    {
        if (group.IsValid)
        {
            for (int index = 0; index < _arrangement.Layers.Count; index++)
            {
                MusicLayer layer = _arrangement.Layers[index];
                if (layer.Group == group || layer.FillGroup == group)
                {
                    return ArrangementTimeline.LayerTint(index);
                }
            }
        }

        return "EditorTrack1";
    }

    private void RefreshPills()
    {
        Pills.Clear();
        int all = _groups.CountIn(Tag.None);
        Pills.Add(new GroupPill(Tag.None, "All", all, !Filter.IsValid));
        foreach (Tag group in _groups.All)
        {
            Pills.Add(new GroupPill(group, SoundGroups.NameOf(group), _groups.CountIn(group), group == Filter));
        }

        OnPropertyChanged(nameof(Hint));
    }

    /// <summary>
    /// Plays a sound from the list, stopping the one playing: a loop plays on until it is stopped, a stinger once; playing the one
    /// that plays stops it.
    /// </summary>
    public void TogglePlay(SoundItem item)
    {
        bool same = _playing == item;
        StopPlaying();
        if (same || _services.Preview?.Invoke() is not { } preview)
        {
            return;
        }

        bool? loop = LoopOf(item);
        SoundHandle handle = loop is { } loops ? preview.Audio.Play(item.Path, loops) : preview.Audio.Play(item.Path);
        if (handle.IsNone)
        {
            return;
        }

        _playing = item;
        _handle = handle;
        _played = 0;
        _loops = loop ?? false;
        _length = _catalog.Find(item.Path)?.Seconds ?? 0;
        item.IsPlaying = true;
        item.Progress = 0;
        item.Pulse = 1;
    }

    /// <summary>Stops the sound the list plays, if any.</summary>
    public void StopPlaying()
    {
        if (_playing is not { } item)
        {
            return;
        }

        _services.Preview?.Invoke()?.Audio.Stop(_handle);
        _playing = null;
        _handle = SoundHandle.None;
        item.IsPlaying = false;
        item.Progress = 0;
        item.Pulse = 1;
    }

    /// <summary>Follows the sound playing: how far it has got, its pulse on the arrangement's beat, and its end when it plays once.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (_playing is not { } item || _services.Preview?.Invoke() is not { } preview)
        {
            return;
        }

        if (!preview.Audio.IsPlaying(_handle))
        {
            StopPlaying();
            return;
        }

        _played += elapsed.TotalSeconds;
        item.Progress = FindProgress();
        double beat = _arrangement.Tempo > 0 ? 60 / _arrangement.Tempo : 0.5;
        double phase = (_played % beat) / beat;
        item.Pulse = PulseLow + ((1 - PulseLow) * (1 - phase));
    }

    private double FindProgress()
    {
        if (_length <= 0)
        {
            return 0;
        }

        if (_loops)
        {
            return (_played % _length) / _length;
        }

        return Math.Min(1, _played / _length);
    }

    /// <summary>Whether a sound file loops when played from the list (not when it is a stinger); null plays a sound as it says.</summary>
    private static bool? LoopOf(SoundItem item)
    {
        if (!IsSoundFile(item.Path))
        {
            return null;
        }

        return item.Detail != "stinger";
    }

    private static bool IsSoundFile(string path)
    {
        return path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
    }

    private bool Matches(string path) => Search.Length == 0 || path.Contains(Search, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// A sound as the list shows it: "4 bars · 96" ("4 bars" beside its group's chip), "87.4 → 96" when its length says another
    /// tempo, or "stinger" when it is too far from any whole number of bars to be a loop stretched to the arrangement.
    /// </summary>
    private string Describe(string path)
    {
        if (!IsSoundFile(path) || _arrangement.Tempo <= 0)
        {
            return "sound";
        }

        ClipInfo? info = _catalog.Find(path);
        if (info is null)
        {
            return "can't be read";
        }

        double found = FoundTempo(info);
        double off = Math.Abs(found - _arrangement.Tempo);
        if (off > _arrangement.Tempo * StingerShare)
        {
            return "stinger";
        }

        if (off > 0.5)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{found:0.#} → {_arrangement.Tempo:0}");
        }

        double bars = Math.Max(1, Math.Round(info.Seconds / BarSeconds));
        string unit = bars == 1 ? "bar" : "bars";
        if (_groups.GroupOf(path).IsValid)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bars:0} {unit}");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bars:0} {unit} · {_arrangement.Tempo:0}");
    }

    private static string DescribeArrangement(string path) => "arrangement";
}
