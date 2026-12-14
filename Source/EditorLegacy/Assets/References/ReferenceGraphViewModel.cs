using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>
/// The references of one file, as a graph on the endless canvas: the file in the middle, what uses it in columns to the left and
/// what it uses in columns to the right, a column per step out to the depths chosen. A file stands one column past the furthest
/// file that names it, so wires run left to right; a column of more than <see cref="GroupAbove"/> files shows them in a card per
/// category. Wires say where a file is named; the kinds of names (by id, in code), the engine's files and the categories can be
/// hidden. A file's card can be put in the middle (kept in a history), opened or shown in the content drawer.
/// </summary>
public sealed partial class ReferenceGraphViewModel : ObservableObject, ICanvasGraph
{
    public const int MaxDepth = 3;

    /// <summary>How many files a column shows apart before it groups them by category (rule R9).</summary>
    public const int GroupAbove = 12;

    /// <summary>How many files a group may hold and still start open as rows.</summary>
    public const int OpenGroupUpTo = 4;

    /// <summary>The room between columns, and between the cards of a column.</summary>
    public const double ColumnGap = 150;
    public const double CardGap = 24;

    private const string EnginePrefix = "Engine/";

    private readonly ReferenceIndex _index;
    private readonly List<string> _history = [];
    private readonly HashSet<string> _toggledGroups = new(StringComparer.Ordinal);
    private int _place;
    private bool _building;

    public ReferenceGraphViewModel(ReferenceIndex index, string focus)
    {
        _index = index;
        _history.Add(focus);
        Focus = focus;
        _index.Changed += Rebuild;
        Rebuild();
    }

    public event Action? BoxesChanged;

    /// <summary>Raised to open a file in its editor.</summary>
    public event Action<string>? OpenRequested;

    /// <summary>Raised to show a file in the content drawer.</summary>
    public event Action<string>? RevealRequested;

    public FlowCanvasView View { get; } = new();

    public ObservableCollection<ReferenceNodeViewModel> Nodes { get; } = [];

    public ObservableCollection<ReferenceLinkViewModel> Links { get; } = [];

    public ObservableCollection<ReferenceHeading> Headings { get; } = [];

    public IEnumerable<CanvasBox> Boxes => Nodes.Select(static node => new CanvasBox(node.X, node.Y, node.Width, node.Height, node.IsSelected));

    /// <summary>The file in the middle.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(FocusPath))]
    public partial string Focus { get; private set; }

    /// <summary>The tab's title: the file's name.</summary>
    public string Title => GetName(Focus);

    /// <summary>The middle column's heading: the file's path.</summary>
    public string FocusPath => Focus.StartsWith(AssetCatalog.CodePrefix + "/", StringComparison.Ordinal) ? Focus[(AssetCatalog.CodePrefix.Length + 1)..] : Focus;

    [ObservableProperty]
    public partial int UsedByDepth { get; private set; } = 1;

    [ObservableProperty]
    public partial int UsesDepth { get; private set; } = 1;

    /// <summary>Whether data assets named by their id show.</summary>
    [ObservableProperty]
    public partial bool ShowsIds { get; set; } = true;

    /// <summary>Whether code that writes a file's path shows.</summary>
    [ObservableProperty]
    public partial bool ShowsCode { get; set; } = true;

    /// <summary>Whether the engine's own files show.</summary>
    [ObservableProperty]
    public partial bool ShowsEngine { get; set; }

    public IReadOnlyList<AssetFilter> Filters => AssetTypes.Filters;

    /// <summary>The category of files shown; the first, All, shows every one.</summary>
    [ObservableProperty]
    public partial AssetFilter Filter { get; set; } = AssetTypes.Filters[0];

    /// <summary>How many files use and are used, past the middle, as the columns' headings count them.</summary>
    [ObservableProperty]
    public partial int UsedByCount { get; private set; }

    [ObservableProperty]
    public partial int UsesCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(IsFileSelected), nameof(IsGroupSelected))]
    public partial ReferenceNodeViewModel? Selected { get; private set; }

    public bool HasSelection => Selected is not null;

    public bool IsFileSelected => Selected is { IsGroup: false };

    public bool IsGroupSelected => Selected is { IsGroup: true };

    /// <summary>The selected file's line under its name: its kind and path; a group's count.</summary>
    [ObservableProperty]
    public partial string SelectedNote { get; private set; } = "";

    [ObservableProperty]
    public partial string SelectedId { get; private set; } = "";

    [ObservableProperty]
    public partial string SelectedFolder { get; private set; } = "";

    [ObservableProperty]
    public partial string SelectedSize { get; private set; } = "";

    [ObservableProperty]
    public partial string SelectedChanged { get; private set; } = "";

    /// <summary>Where the selected file is named, file by file.</summary>
    public ObservableCollection<ReferenceEntry> NamedBy { get; } = [];

    /// <summary>What the selected file names.</summary>
    public ObservableCollection<ReferenceEntry> Names { get; } = [];

    /// <summary>The selected group's files, a section per kind.</summary>
    public ObservableCollection<ReferenceSection> Sections { get; } = [];

    public bool CanGoBack => _place > 0;

    public bool CanGoForward => _place < _history.Count - 1;

    public bool CanShowMoreUsedBy => UsedByDepth < MaxDepth;

    public bool CanShowFewerUsedBy => UsedByDepth > 1;

    public bool CanShowMoreUses => UsesDepth < MaxDepth;

    public bool CanShowFewerUses => UsesDepth > 1;

    public void Select(ReferenceNodeViewModel? node)
    {
        if (Selected is { } previous)
        {
            previous.IsSelected = false;
        }

        Selected = node;
        if (node is not null)
        {
            node.IsSelected = true;
        }

        Describe(node);
        BoxesChanged?.Invoke();
    }

    /// <summary>Shows every card and the headings over them, no bigger than their own size.</summary>
    public void Frame(double width, double height)
    {
        if (Nodes.Count == 0)
        {
            return;
        }

        double minX = Nodes.Min(static node => node.X);
        double minY = Nodes.Min(static node => node.Y);
        double maxX = Nodes.Max(static node => node.X + node.Width);
        double maxY = Nodes.Max(static node => node.Y + node.Height);
        if (Headings.Count > 0)
        {
            minY = Math.Min(minY, Headings.Min(static heading => heading.Y));
        }

        View.Frame(minX, minY, maxX, maxY, width, height);
    }

    /// <summary>Selects the next card after the selected one whose name holds the text; null when none does.</summary>
    public ReferenceNodeViewModel? Find(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        List<ReferenceNodeViewModel> ordered = [.. Nodes.OrderBy(static node => node.X).ThenBy(static node => node.Y)];
        int start = Selected is null ? -1 : ordered.IndexOf(Selected);
        for (int step = 1; step <= ordered.Count; step++)
        {
            ReferenceNodeViewModel node = ordered[(start + step + ordered.Count) % ordered.Count];
            bool matches = node.Name.Contains(text, StringComparison.OrdinalIgnoreCase) || node.Rows.Any(row => row.Name.Contains(text, StringComparison.OrdinalIgnoreCase));
            if (matches)
            {
                Select(node);
                return node;
            }
        }

        return null;
    }

    /// <summary>Puts the file in the middle, after the history's present place.</summary>
    [RelayCommand]
    public void Center(string? path)
    {
        if (path is null || path == Focus)
        {
            return;
        }

        _history.RemoveRange(_place + 1, _history.Count - _place - 1);
        _history.Add(path);
        _place = _history.Count - 1;
        GoTo(path);
    }

    [RelayCommand]
    public void Back()
    {
        if (CanGoBack)
        {
            _place--;
            GoTo(_history[_place]);
        }
    }

    [RelayCommand]
    public void Forward()
    {
        if (CanGoForward)
        {
            _place++;
            GoTo(_history[_place]);
        }
    }

    [RelayCommand]
    public void Open(string? path)
    {
        if (path is not null)
        {
            OpenRequested?.Invoke(path);
        }
    }

    [RelayCommand]
    public void Reveal(string? path)
    {
        if (path is not null)
        {
            RevealRequested?.Invoke(path);
        }
    }

    [RelayCommand]
    public void ShowMoreUsedBy() => SetDepths(UsedByDepth + 1, UsesDepth);

    [RelayCommand]
    public void ShowFewerUsedBy() => SetDepths(UsedByDepth - 1, UsesDepth);

    [RelayCommand]
    public void ShowMoreUses() => SetDepths(UsedByDepth, UsesDepth + 1);

    [RelayCommand]
    public void ShowFewerUses() => SetDepths(UsedByDepth, UsesDepth - 1);

    /// <summary>Opens a folded group as rows, or folds an open one.</summary>
    [RelayCommand]
    public void ToggleGroup(ReferenceNodeViewModel? group)
    {
        if (group is not { IsGroup: true })
        {
            return;
        }

        if (!_toggledGroups.Remove(group.Key))
        {
            _toggledGroups.Add(group.Key);
        }

        Rebuild();
    }

    /// <summary>Stops following the index, as the tab closes.</summary>
    public void Close() => _index.Changed -= Rebuild;

    partial void OnShowsIdsChanged(bool value) => Rebuild();

    partial void OnShowsCodeChanged(bool value) => Rebuild();

    partial void OnShowsEngineChanged(bool value) => Rebuild();

    partial void OnFilterChanged(AssetFilter value) => Rebuild();

    private void GoTo(string path)
    {
        Focus = path;
        _toggledGroups.Clear();
        Rebuild();
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        BackCommand.NotifyCanExecuteChanged();
        ForwardCommand.NotifyCanExecuteChanged();
    }

    private void SetDepths(int usedBy, int uses)
    {
        UsedByDepth = Math.Clamp(usedBy, 1, MaxDepth);
        UsesDepth = Math.Clamp(uses, 1, MaxDepth);
        OnPropertyChanged(nameof(CanShowMoreUsedBy));
        OnPropertyChanged(nameof(CanShowFewerUsedBy));
        OnPropertyChanged(nameof(CanShowMoreUses));
        OnPropertyChanged(nameof(CanShowFewerUses));
        Rebuild();
    }

    /// <summary>Lays the graph out again from the index, keeping the selected card when it still shows.</summary>
    private void Rebuild()
    {
        if (_building)
        {
            return;
        }

        _building = true;
        string? selected = Selected?.Key;
        ReferenceLayout layout = ReferenceLayout.Build(this);
        Nodes.Clear();
        Links.Clear();
        Headings.Clear();
        foreach (ReferenceHeading heading in layout.Headings)
        {
            Headings.Add(heading);
        }

        foreach (ReferenceNodeViewModel node in layout.Nodes)
        {
            Nodes.Add(node);
        }

        foreach (ReferenceLinkViewModel link in layout.Links)
        {
            Links.Add(link);
        }

        UsedByCount = layout.UsedByCount;
        UsesCount = layout.UsesCount;
        ReferenceNodeViewModel? kept = Nodes.FirstOrDefault(node => node.Key == selected) ?? Nodes.FirstOrDefault(static node => node.IsFocus);
        _building = false;
        Select(kept);
    }

    /// <summary>Whether a file shows: in the category chosen, the engine's only when they show, code only when it shows.</summary>
    internal bool Shows(string path)
    {
        if (path == Focus)
        {
            return true;
        }

        if (!ShowsEngine && path.StartsWith(EnginePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        AssetType type = AssetTypes.Find(path);
        if (!ShowsCode && type == AssetTypes.Code)
        {
            return false;
        }

        return Filter.Types.Count == 0 || Filter.Types.Contains(type);
    }

    /// <summary>Whether a name of this kind shows.</summary>
    internal bool Shows(ContentLink link)
    {
        return link.Kind switch
        {
            ContentLinkKind.Id => ShowsIds,
            ContentLinkKind.Code => ShowsCode,
            _ => true,
        };
    }

    internal ReferenceIndex Index => _index;

    internal bool IsToggled(string key) => _toggledGroups.Contains(key);

    internal static string GetName(string path)
    {
        string file = Path.GetFileName(path);
        if (AssetTypes.Find(path) == AssetTypes.Code)
        {
            return file;
        }

        int dot = file.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 ? file[..dot] : file;
    }

    internal static string GetFolder(string path)
    {
        string shown = path.StartsWith(AssetCatalog.CodePrefix + "/", StringComparison.Ordinal) ? path[(AssetCatalog.CodePrefix.Length + 1)..] : path;
        int slash = shown.LastIndexOf('/');
        return slash > 0 ? shown[..slash] : "";
    }

    /// <summary>What kind of file it is, as a card's header says: a data asset's type (<c>Quest</c>), else its type's name.</summary>
    internal string GetKind(string path, AssetType type)
    {
        if (type != AssetTypes.Data || _index.GetFullPath(path) is not { } fullPath || !File.Exists(fullPath))
        {
            return type.Name;
        }

        string? dataType = DataFileType.Read(fullPath);
        if (string.IsNullOrEmpty(dataType))
        {
            return type.Name;
        }

        return char.ToUpperInvariant(dataType[0]) + dataType[1..];
    }

    private void Describe(ReferenceNodeViewModel? node)
    {
        NamedBy.Clear();
        Names.Clear();
        Sections.Clear();
        SelectedId = "";
        SelectedFolder = "";
        SelectedSize = "";
        SelectedChanged = "";
        SelectedNote = "";
        if (node is null)
        {
            return;
        }

        if (node.IsGroup)
        {
            SelectedNote = node.Rows.Count == 1 ? "1 file" : $"{node.Rows.Count} files";
            DescribeGroup(node);
            return;
        }

        string path = node.Path!;
        SelectedNote = $"{node.Kind} · {FocusPathOf(path)}";
        SelectedId = _index.GetId(path) ?? "";
        SelectedFolder = node.Folder;
        if (_index.GetFullPath(path) is { } fullPath && File.Exists(fullPath))
        {
            FileInfo info = new(fullPath);
            SelectedSize = FormatSize(info.Length);
            SelectedChanged = info.LastWriteTime.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture);
        }

        foreach (ContentLink link in _index.GetUsers(path).Where(Shows))
        {
            NamedBy.Add(CreateEntry(link.From, link.Where));
        }

        foreach (ContentLink link in _index.GetUses(path).Where(Shows))
        {
            Names.Add(CreateEntry(link.To, link.Where));
        }
    }

    /// <summary>A section per kind of file in the group, each file with where the files left of it name it.</summary>
    private void DescribeGroup(ReferenceNodeViewModel group)
    {
        foreach (IGrouping<AssetType, ReferenceRowViewModel> kind in group.Rows.GroupBy(static row => row.Type))
        {
            List<ReferenceEntry> entries = [];
            foreach (ReferenceRowViewModel row in kind)
            {
                string where = DescribeWhere(group, row.Path);
                entries.Add(new ReferenceEntry(row.Path, row.Name, row.Type, where, row.Folder));
            }

            string title = GetPlural(kind.Key);
            Sections.Add(new ReferenceSection(kind.Key, title, entries));
        }
    }

    /// <summary>Where the cards beside a group's file name it, by the first step of each place (an entity's name), once each.</summary>
    private string DescribeWhere(ReferenceNodeViewModel group, string path)
    {
        IEnumerable<ContentLink> links = group.Side == ReferenceSide.UsedBy ? _index.GetUses(path) : _index.GetUsers(path);
        HashSet<string> beside = [.. Nodes.Where(node => node.Column == group.Column - (int)group.Side && node.Path is not null).Select(static node => node.Path!)];
        List<string> places = [];
        foreach (ContentLink link in links)
        {
            string other = group.Side == ReferenceSide.UsedBy ? link.To : link.From;
            if (!beside.Contains(other))
            {
                continue;
            }

            int step = link.Where.IndexOf(ContentNames.Separator, StringComparison.Ordinal);
            string place = step > 0 ? link.Where[..step] : link.Where;
            if (!places.Contains(place))
            {
                places.Add(place);
            }
        }

        return string.Join(" · ", places);
    }

    private ReferenceEntry CreateEntry(string path, string where)
    {
        AssetType type = AssetTypes.Find(path);
        string name = GetName(path);
        string folder = GetFolder(path);
        return new ReferenceEntry(path, name, type, where, folder);
    }

    private static string FocusPathOf(string path)
    {
        return path.StartsWith(AssetCatalog.CodePrefix + "/", StringComparison.Ordinal) ? path[(AssetCatalog.CodePrefix.Length + 1)..] : path;
    }

    internal static string GetPlural(AssetType type)
    {
        if (type == AssetTypes.Code || type == AssetTypes.Audio || type == AssetTypes.Data || type == AssetTypes.Foliage)
        {
            return type.Name;
        }

        return type.Name + "s";
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        double kilobytes = bytes / 1024.0;
        if (kilobytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kilobytes:0.#} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{kilobytes / 1024:0.#} MB");
    }

    /// <summary>The boxes of a flow's nodes from its file, fitted into the middle card's preview.</summary>
    internal IReadOnlyList<CanvasBox> ReadFlowPreview(string path)
    {
        if (AssetTypes.Find(path) != AssetTypes.Flow || _index.GetFullPath(path) is not { } fullPath || !File.Exists(fullPath))
        {
            return [];
        }

        List<(double X, double Y)> places = [];
        try
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            using JsonDocument document = JsonDocument.Parse(bytes, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            if (!document.RootElement.TryGetProperty("nodes", out JsonElement nodes) || nodes.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            foreach (JsonElement node in nodes.EnumerateArray())
            {
                if (node.TryGetProperty("x", out JsonElement x) && node.TryGetProperty("y", out JsonElement y) && x.ValueKind == JsonValueKind.Number && y.ValueKind == JsonValueKind.Number)
                {
                    places.Add((x.GetDouble(), y.GetDouble()));
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }

        return FitPreview(places);
    }

    /// <summary>Scales node places (each a flow node, 200 by 80 canvas units) into the preview, keeping their proportions.</summary>
    private static List<CanvasBox> FitPreview(List<(double X, double Y)> places)
    {
        const double nodeWidth = 200;
        const double nodeHeight = 80;
        const double previewWidth = ReferenceNodeViewModel.WideWidth - 36;
        const double previewHeight = ReferenceNodeViewModel.PreviewHeight - 16;
        if (places.Count == 0)
        {
            return [];
        }

        double minX = places.Min(static place => place.X);
        double minY = places.Min(static place => place.Y);
        double width = places.Max(static place => place.X) - minX + nodeWidth;
        double height = places.Max(static place => place.Y) - minY + nodeHeight;
        double scale = Math.Min(previewWidth / width, previewHeight / height);
        double left = (previewWidth - (width * scale)) / 2;
        double top = (previewHeight - (height * scale)) / 2;
        List<CanvasBox> boxes = [];
        foreach ((double x, double y) in places)
        {
            CanvasBox box = new(left + ((x - minX) * scale), top + ((y - minY) * scale), nodeWidth * scale * 0.8, nodeHeight * scale * 0.35, false);
            boxes.Add(box);
        }

        return boxes;
    }
}
