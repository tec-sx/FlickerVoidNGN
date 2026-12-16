using Straylight.Editor.Core.Setups.Files;
using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Tools.Builder.Formats;

using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups.Motions;

/// <summary>
/// The setup editor's Motion map view (board 13): every motion of the maps the setup previews with, each entry with its tags, what it
/// plays and the map it is from, the winners for the preview's tags, and the selected entry's values, its rivals, the stack of maps
/// and what asks for its motion. Entries are edited in their maps, which are kept unsaved through <see cref="ISetupMotionMaps"/>.
/// </summary>
public sealed partial class SetupMotionMapViewModel : ObservableObject
{
    /// <summary>The prefix the table and the file picker name a setup's timeline by.</summary>
    public const string TimelinePrefix = "Timelines/";

    private static readonly string[] s_played = [ClipFile.Extension, BlendSpaceFile.Extension, ".glb", ".gltf"];
    private static readonly string[] s_maps = [MotionMapFile.Extension];

    private readonly PoseGraphFile _setup;
    private readonly string _folder;
    private readonly Action _setupEdited;
    private readonly ISetupMotionMaps? _maps;
    private readonly Func<string, IReadOnlyList<string>> _askedInCode;
    private readonly Func<string, string> _describe;
    private readonly Action<string> _status;
    private readonly List<(string Path, MotionMapFile Map)> _stack = [];
    private List<MotionGroupRow> _all = [];

    /// <param name="path">The setup file's path, whose folder the table's paths start from.</param>
    /// <param name="setup">The setup, whose preview stack is edited in place.</param>
    /// <param name="setupEdited">Told after the stack changes.</param>
    /// <param name="maps">Opens the maps and keeps the edited ones unsaved; none shows no maps.</param>
    /// <param name="files">The content's files of the given extensions, for the pickers.</param>
    /// <param name="askedInCode">The code files naming a motion, by name.</param>
    /// <param name="describe">A played file's length and looping (<c>4.20 s, loop</c>), or empty.</param>
    /// <param name="status">Shows a line in the editor's status bar.</param>
    public SetupMotionMapViewModel(
        string path,
        PoseGraphFile setup,
        Action setupEdited,
        ISetupMotionMaps? maps,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? files = null,
        Func<string, IReadOnlyList<string>>? askedInCode = null,
        Func<string, string>? describe = null,
        Action<string>? status = null)
    {
        _setup = setup;
        string folder = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
        _folder = folder.Length == 0 ? "" : folder + "/";
        _setupEdited = setupEdited;
        _maps = maps;
        _askedInCode = askedInCode ?? (static _ => []);
        _describe = describe ?? (static _ => "");
        _status = status ?? (static _ => { });
        Func<IReadOnlyList<string>, IReadOnlyList<string>> find = files ?? (static _ => []);
        PlaysPicker = new AssetPickerViewModel(() => FindPlayable(find), false, ChoosePlays);
        MapPicker = new AssetPickerViewModel(() => find(s_maps), false, ChooseMap);
        PreviewTags.CollectionChanged += (_, _) => Mark();
        Reload();
    }

    /// <summary>Raised after the maps or their entries change, so the other views show the variations anew.</summary>
    public event Action? Changed;

    /// <summary>The tags the winners are picked for: the live character's while <see cref="UsesLiveTags"/>, else the chips.</summary>
    public ObservableCollection<string> PreviewTags { get; } = [];

    /// <summary>The motions shown, those the filter leaves.</summary>
    public ObservableCollection<MotionGroupRow> Motions { get; } = [];

    /// <summary>The stack the setup previews with, the top first.</summary>
    public ObservableCollection<MotionMapRow> Maps { get; } = [];

    /// <summary>The stack the setup previews with, which the States view takes its variations from.</summary>
    public MotionStack Stack => new([.. _stack.Select(static item => item.Map)]);

    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    /// <summary>Whether the entries the preview's tags pick are marked.</summary>
    [ObservableProperty]
    public partial bool MarksWinners { get; set; } = true;

    /// <summary>Whether the preview takes the live character's tags as they change.</summary>
    [ObservableProperty]
    public partial bool UsesLiveTags { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEntry), nameof(EntryTitle), nameof(EntrySubtitle), nameof(EntryWins), nameof(EntryName), nameof(EntryMotion))]
    [NotifyPropertyChangedFor(nameof(EntryTags), nameof(EntryKind), nameof(EntryBlendIn), nameof(Candidates), nameof(AskedFor), nameof(CandidatesTitle))]
    public partial MotionEntryRow? SelectedEntry { get; set; }

    public bool HasEntry => SelectedEntry is not null;

    public string EntryTitle => SelectedEntry?.Name ?? "";

    public string EntrySubtitle => SelectedEntry is { } row ? $"{row.Motion} · {row.From}" : "";

    public bool EntryWins => SelectedEntry is { } row && Wins(row);

    /// <summary>The motions an entry can be moved to.</summary>
    public IReadOnlyList<string> MotionNames => [.. _all.Select(static motion => motion.Name)];

    /// <summary>The played file, or the setup's timeline under <see cref="TimelinePrefix"/>, of the selected entry.</summary>
    public AssetPickerViewModel PlaysPicker { get; }

    /// <summary>Adds a map to the top of the stack.</summary>
    public AssetPickerViewModel MapPicker { get; }

    public string EntryName
    {
        get => SelectedEntry?.Name ?? "";
        set
        {
            string name = value.Trim();
            if (SelectedEntry is not { } row || name.Length == 0 || name == row.Name || FindEntries(row).Any(entry => entry.Name == name))
            {
                OnPropertyChanged();
                return;
            }

            row.Entry.Name = name;
            Edited(row, row.Motion, name);
        }
    }

    /// <summary>The motion the selected entry is a way of doing; setting it moves the entry to that motion in its map.</summary>
    public string EntryMotion
    {
        get => SelectedEntry?.Motion ?? "";
        set
        {
            if (SelectedEntry is not { } row || value.Length == 0 || value == row.Motion || Open(row.Map) is not { } map)
            {
                return;
            }

            List<MotionEntry> from = map.Motions[row.Motion];
            from.Remove(row.Entry);
            if (from.Count == 0)
            {
                map.Motions.Remove(row.Motion);
            }

            if (!map.Motions.TryGetValue(value, out List<MotionEntry>? to))
            {
                to = [];
                map.Motions[value] = to;
            }

            to.Add(row.Entry);
            Edited(row, value, row.Name);
        }
    }

    public IReadOnlyList<string> EntryTags => SelectedEntry?.Tags ?? [];

    /// <summary>What the selected entry plays and, for a file, its length and looping.</summary>
    public string EntryKind
    {
        get
        {
            if (SelectedEntry is not { } row)
            {
                return "";
            }

            string described = row.Entry.Timeline.Length == 0 ? _describe(row.Entry.Plays) : "";
            return described.Length == 0 ? row.Kind : $"{row.Kind}, {described}";
        }
    }

    /// <summary>The seconds the selected entry blends in over, as text; empty takes its state's.</summary>
    public string EntryBlendIn
    {
        get => SelectedEntry?.Entry.BlendIn is { } seconds ? seconds.ToString("0.00", CultureInfo.InvariantCulture) : "";
        set
        {
            if (SelectedEntry is not { } row)
            {
                return;
            }

            float? seconds = null;
            if (value.Trim().Length > 0)
            {
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) || parsed < 0)
                {
                    OnPropertyChanged();
                    return;
                }

                seconds = parsed;
            }

            if (row.Entry.BlendIn == seconds)
            {
                return;
            }

            row.Entry.BlendIn = seconds;
            Edited(row, row.Motion, row.Name);
        }
    }

    public string CandidatesTitle => SelectedEntry is { } row ? $"Candidates for {row.Motion}" : "Candidates";

    /// <summary>The entries of the selected entry's motion, the winner first, then those that could play by how many tags they are for.</summary>
    public IReadOnlyList<MotionCandidateRow> Candidates
    {
        get
        {
            if (SelectedEntry is not { } selected)
            {
                return [];
            }

            MotionEntry? winner = FindWinner(selected.Motion);
            List<MotionEntryRow> rows = [.. EntriesOf(selected.Motion)];
            IEnumerable<MotionEntryRow> ordered = rows
                .OrderByDescending(row => ReferenceEquals(row.Entry, winner))
                .ThenByDescending(Holds)
                .ThenByDescending(static row => row.Entry.Tags.Count);
            List<MotionCandidateRow> candidates = [];
            foreach (MotionEntryRow row in ordered)
            {
                string note = Describe(row);
                bool wins = ReferenceEquals(row.Entry, winner);
                bool holds = Holds(row);
                candidates.Add(new MotionCandidateRow(row.Name, note, wins, holds));
            }

            return candidates;
        }
    }

    /// <summary>The states of the setup's machines doing the selected entry's motion, then the code files naming it.</summary>
    public IReadOnlyList<MotionAskerRow> AskedFor
    {
        get
        {
            if (SelectedEntry is not { } row)
            {
                return [];
            }

            List<MotionAskerRow> askers = [];
            foreach ((string machineName, SetupMachine machine) in _setup.Machines)
            {
                foreach ((string stateName, SetupState state) in machine.States)
                {
                    string motion = state.Motion.Length == 0 ? stateName : state.Motion;
                    if (state.Plays.Length == 0 && motion == row.Motion)
                    {
                        askers.Add(new MotionAskerRow($"{machineName} · {stateName}", "state"));
                    }
                }
            }

            IReadOnlyList<string> code = _askedInCode(row.Motion);
            askers.AddRange(code.Select(static file => new MotionAskerRow(file, "C#")));
            return askers;
        }
    }

    public void AddPreviewTag(string tag)
    {
        string name = tag.Trim();
        if (name.Length > 0 && !PreviewTags.Contains(name))
        {
            PreviewTags.Add(name);
        }
    }

    public void RemovePreviewTag(string tag) => PreviewTags.Remove(tag);

    /// <summary>Previews with the live character's tags while <see cref="UsesLiveTags"/>; none leaves the chips as they are.</summary>
    public void ShowLive(IReadOnlyList<string>? tags)
    {
        if (!UsesLiveTags || tags is null || PreviewTags.SequenceEqual(tags))
        {
            return;
        }

        PreviewTags.Clear();
        foreach (string tag in tags)
        {
            PreviewTags.Add(tag);
        }
    }

    /// <summary>Selects the entry of the motion by its name, as the States view's variations open it.</summary>
    public void Select(string motion, string name)
    {
        MotionEntryRow? row = EntriesOf(motion).FirstOrDefault(entry => entry.Name == name);
        SelectEntry(row);
    }

    public void SelectEntry(MotionEntryRow? row)
    {
        if (SelectedEntry is { } previous)
        {
            previous.IsSelected = false;
        }

        if (row is not null)
        {
            row.IsSelected = true;
        }

        SelectedEntry = row;
        PlaysPicker.Current = row is null ? null : PlayedPath(row.Entry);
        ShowStatus();
    }

    /// <summary>Adds a motion with one entry for no tags to the top map, and selects it.</summary>
    public void AddMotion(string motion)
    {
        string name = motion.Trim();
        if (name.Length == 0 || _all.Any(group => group.Name == name) || _stack.Count == 0)
        {
            return;
        }

        (string path, MotionMapFile map) = _stack[0];
        map.Motions[name] = [new MotionEntry { Name = name }];
        _maps?.Edited(path);
        Rebuild();
        Select(name, name);
    }

    /// <summary>Adds an entry for no tags to the motion in the top map, named after the motion, and selects it.</summary>
    public void AddEntry(string motion)
    {
        if (_stack.Count == 0 || motion.Length == 0)
        {
            return;
        }

        (string path, MotionMapFile map) = _stack[0];
        if (!map.Motions.TryGetValue(motion, out List<MotionEntry>? entries))
        {
            entries = [];
            map.Motions[motion] = entries;
        }

        HashSet<string> taken = [.. EntriesOf(motion).Select(static row => row.Name)];
        int number = 2;
        while (taken.Contains($"{motion}_{number}"))
        {
            number++;
        }

        string name = $"{motion}_{number}";
        entries.Add(new MotionEntry { Name = name });
        _maps?.Edited(path);
        Rebuild();
        Select(motion, name);
    }

    public void RemoveEntry(MotionEntryRow row)
    {
        if (Open(row.Map) is not { } map || !map.Motions.TryGetValue(row.Motion, out List<MotionEntry>? entries))
        {
            return;
        }

        entries.Remove(row.Entry);
        if (entries.Count == 0)
        {
            map.Motions.Remove(row.Motion);
        }

        _maps?.Edited(row.Map);
        Rebuild();
        SelectEntry(null);
    }

    public void AddEntryTag(string tag)
    {
        string name = tag.Trim();
        if (SelectedEntry is not { } row || name.Length == 0 || row.Entry.Tags.Contains(SetupTags.Get(name)))
        {
            return;
        }

        row.Entry.Tags.Add(SetupTags.Get(name));
        Edited(row, row.Motion, row.Name);
    }

    public void RemoveEntryTag(string tag)
    {
        if (SelectedEntry is { } row && row.Entry.Tags.Remove(SetupTags.Get(tag)))
        {
            Edited(row, row.Motion, row.Name);
        }
    }

    /// <summary>Moves a map of the stack to the place, the top being 0.</summary>
    public void MoveMap(MotionMapRow row, int index)
    {
        int from = _setup.PreviewMotions.IndexOf(row.Path);
        int to = Math.Clamp(index, 0, _setup.PreviewMotions.Count - 1);
        if (from < 0 || from == to)
        {
            return;
        }

        _setup.PreviewMotions.RemoveAt(from);
        _setup.PreviewMotions.Insert(to, row.Path);
        StackChanged();
    }

    public void RemoveMap(MotionMapRow row)
    {
        if (_setup.PreviewMotions.Remove(row.Path))
        {
            StackChanged();
        }
    }

    /// <summary>Reads the stack and its maps again, after a change made elsewhere such as an undo.</summary>
    public void Reload()
    {
        _stack.Clear();
        foreach (string path in _setup.PreviewMotions)
        {
            if (Open(path) is { } map)
            {
                _stack.Add((path, map));
            }
        }

        Maps.Clear();
        foreach ((string path, MotionMapFile map) in _stack)
        {
            Maps.Add(new MotionMapRow(path, map.Motions.Values.Sum(static entries => entries.Count)));
        }

        Rebuild();
        if (SelectedEntry is { } selected)
        {
            Select(selected.Motion, selected.Name);
        }
    }

    /// <summary>Whether the map at the path is one the preview shows.</summary>
    public bool Uses(string path) => _stack.Any(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));

    partial void OnFilterChanged(string value) => Show();

    partial void OnMarksWinnersChanged(bool value) => Mark();

    private MotionMapFile? Open(string path) => _maps?.Open(path);

    private void ChooseMap(string? path)
    {
        if (path is null || _setup.PreviewMotions.Contains(path))
        {
            return;
        }

        _setup.PreviewMotions.Insert(0, path);
        StackChanged();
    }

    private void ChoosePlays(string? path)
    {
        if (SelectedEntry is not { } row || path is null)
        {
            return;
        }

        if (path.StartsWith(TimelinePrefix, StringComparison.Ordinal) && _setup.Timelines.ContainsKey(path[TimelinePrefix.Length..]))
        {
            row.Entry.Timeline = path[TimelinePrefix.Length..];
            row.Entry.Plays = "";
        }
        else
        {
            row.Entry.Plays = path;
            row.Entry.Timeline = "";
        }

        Edited(row, row.Motion, row.Name);
    }

    private IReadOnlyList<string> FindPlayable(Func<IReadOnlyList<string>, IReadOnlyList<string>> find)
    {
        IReadOnlyList<string> files = find(s_played);
        return [.. files, .. _setup.Timelines.Keys.Select(static name => TimelinePrefix + name)];
    }

    private void StackChanged()
    {
        _setupEdited();
        Reload();
    }

    /// <summary>Keeps the row's map unsaved and shows the table again with the entry selected where it now is.</summary>
    private void Edited(MotionEntryRow row, string motion, string name)
    {
        _maps?.Edited(row.Map);
        Rebuild();
        Select(motion, name);
        OnPropertyChanged(nameof(MotionNames));
    }

    /// <summary>The motions in the order the base map (the bottom) has them, then those only higher maps add, each entry the top map's first.</summary>
    private void Rebuild()
    {
        List<string> motions = [];
        for (int index = _stack.Count - 1; index >= 0; index--)
        {
            foreach (string motion in _stack[index].Map.Motions.Keys)
            {
                if (!motions.Contains(motion))
                {
                    motions.Add(motion);
                }
            }
        }

        Dictionary<string, MotionGroupRow> previous = _all.ToDictionary(static group => group.Name);
        List<MotionGroupRow> groups = [];
        foreach (string motion in motions)
        {
            List<MotionEntryRow> rows = [];
            foreach ((string path, MotionMapFile map) in _stack)
            {
                if (map.Motions.TryGetValue(motion, out List<MotionEntry>? entries))
                {
                    rows.AddRange(entries.Select(entry => CreateRow(motion, entry, path)));
                }
            }

            MotionGroupRow group = new(motion, rows);
            if (previous.TryGetValue(motion, out MotionGroupRow? before))
            {
                group.IsExpanded = before.IsExpanded;
            }

            groups.Add(group);
        }

        _all = groups;
        OnPropertyChanged(nameof(MotionNames));
        Show();
        Mark();
        Changed?.Invoke();
    }

    private MotionEntryRow CreateRow(string motion, MotionEntry entry, string map)
    {
        string plays = entry.Timeline.Length > 0 ? TimelinePrefix + entry.Timeline : Shorten(entry.Plays);
        return new MotionEntryRow(motion, entry, map, plays, KindOf(entry));
    }

    private string Shorten(string path)
    {
        return _folder.Length > 0 && path.StartsWith(_folder, StringComparison.OrdinalIgnoreCase) ? path[_folder.Length..] : path;
    }

    private static string KindOf(MotionEntry entry)
    {
        if (entry.Timeline.Length > 0)
        {
            return "Timeline";
        }

        string plays = entry.Plays;
        int take = plays.IndexOf('#', StringComparison.Ordinal);
        string file = take < 0 ? plays : plays[..take];
        string extension = Path.GetExtension(file).ToLowerInvariant();
        return extension switch
        {
            ClipFile.Extension => "Clip",
            BlendSpaceFile.Extension => "Blend space",
            ".glb" or ".gltf" => "Take",
            _ => "",
        };
    }

    private static string? PlayedPath(MotionEntry entry)
    {
        if (entry.Timeline.Length > 0)
        {
            return TimelinePrefix + entry.Timeline;
        }

        return entry.Plays.Length > 0 ? entry.Plays : null;
    }

    /// <summary>Shows the motions the filter leaves: a motion whose name matches with all its entries, else the entries matching.</summary>
    private void Show()
    {
        string filter = Filter.Trim();
        Motions.Clear();
        foreach (MotionGroupRow group in _all)
        {
            if (filter.Length == 0 || group.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                Motions.Add(group);
                continue;
            }

            List<MotionEntryRow> matching = [.. group.Entries.Where(row => Matches(row, filter))];
            if (matching.Count > 0)
            {
                Motions.Add(new MotionGroupRow(group.Name, matching));
            }
        }
    }

    private static bool Matches(MotionEntryRow row, string filter)
    {
        return row.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || row.Plays.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || row.Tags.Any(tag => tag.Contains(filter, StringComparison.OrdinalIgnoreCase));
    }

    private void Mark()
    {
        foreach (MotionGroupRow group in _all)
        {
            MotionEntry? winner = FindWinner(group.Name);
            foreach (MotionEntryRow row in group.Entries)
            {
                row.IsCandidate = Holds(row);
                row.IsWinner = MarksWinners && ReferenceEquals(row.Entry, winner);
                row.Chips = [.. row.Entry.Tags.Select(tag => new MotionTagChip(SetupTags.Name(tag), HoldsTag(tag)))];
            }
        }

        OnPropertyChanged(nameof(EntryWins));
        OnPropertyChanged(nameof(Candidates));
        ShowStatus();
    }

    private bool Wins(MotionEntryRow row) => ReferenceEquals(row.Entry, FindWinner(row.Motion));

    private MotionEntry? FindWinner(string motion) => Stack.FindEntry(motion, HoldsTag);

    private bool HoldsTag(Tag tag) => PreviewTags.Contains(SetupTags.Name(tag), StringComparer.OrdinalIgnoreCase);

    private bool Holds(MotionEntryRow row) => row.Entry.Tags.All(HoldsTag);

    private string Describe(MotionEntryRow row)
    {
        if (!Holds(row))
        {
            string[] missing = [.. row.Entry.Tags.Where(tag => !HoldsTag(tag)).Select(static tag => SetupTags.Name(tag))];
            return $"needs {string.Join(", ", missing)}";
        }

        int count = row.Entry.Tags.Count;
        if (count == 0)
        {
            return "default";
        }

        return count == 1 ? "1 tag" : $"{count} tags";
    }

    private IEnumerable<MotionEntryRow> EntriesOf(string motion) => _all.FirstOrDefault(group => group.Name == motion)?.Entries ?? [];

    /// <summary>The other entries of the row's motion in its map, whose names it may not take.</summary>
    private IEnumerable<MotionEntry> FindEntries(MotionEntryRow row)
    {
        if (Open(row.Map) is not { } map || !map.Motions.TryGetValue(row.Motion, out List<MotionEntry>? entries))
        {
            return [];
        }

        return entries.Where(entry => !ReferenceEquals(entry, row.Entry));
    }

    /// <summary>Tells which entry the preview's tags play for the selected entry's motion (<c>Idle with Carry.Lantern plays Idle_Lantern</c>).</summary>
    private void ShowStatus()
    {
        if (SelectedEntry is not { } row)
        {
            return;
        }

        string with = "";
        if (PreviewTags.Count > 0)
        {
            string tags = PreviewTags[0];
            if (PreviewTags.Count > 1)
            {
                string[] first = [.. PreviewTags.Take(PreviewTags.Count - 1)];
                tags = $"{string.Join(", ", first)} and {PreviewTags[^1]}";
            }

            with = $" with {tags}";
        }

        MotionEntry? winner = FindWinner(row.Motion);
        string plays = winner is null ? "plays nothing" : $"plays {winner.Name}";
        _status($"{row.Motion}{with} {plays}");
    }
}
