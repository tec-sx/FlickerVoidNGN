using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EditorLegacy.Assets.References;

/// <summary>
/// Lays a file's references out in columns: each side walked out from the middle to its depth, a file placed one column past the
/// furthest file beside it that names it (so a file two steps out by one way and one by another stands two out), a column's files ordered by category and name, and grouped by
/// category past <see cref="ReferenceGraphViewModel.GroupAbove"/>; the wires joined so two cards share one.
/// </summary>
internal sealed class ReferenceLayout
{
    /// <summary>How far above the highest card the headings stand.</summary>
    private const double HeadingRoom = 34;

    private readonly ReferenceGraphViewModel _graph;
    private readonly ReferenceIndex _index;
    private readonly Dictionary<string, (ReferenceNodeViewModel Node, int Row)> _anchors = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _chipKinds = new(StringComparer.Ordinal);

    private ReferenceLayout(ReferenceGraphViewModel graph)
    {
        _graph = graph;
        _index = graph.Index;
    }

    public List<ReferenceNodeViewModel> Nodes { get; } = [];

    public List<ReferenceLinkViewModel> Links { get; } = [];

    public List<ReferenceHeading> Headings { get; } = [];

    public int UsedByCount { get; private set; }

    public int UsesCount { get; private set; }

    public static ReferenceLayout Build(ReferenceGraphViewModel graph)
    {
        ReferenceLayout layout = new(graph);
        layout.Lay();
        return layout;
    }

    private void Lay()
    {
        string focus = _graph.Focus;
        ReferenceNodeViewModel middle = CreateFile(focus, ReferenceSide.Focus, 0);
        Nodes.Add(middle);
        _anchors[Anchor(ReferenceSide.Focus, focus)] = (middle, -1);
        Side usedBy = Walk(ReferenceSide.UsedBy, _graph.UsedByDepth);
        Side uses = Walk(ReferenceSide.Uses, _graph.UsesDepth);
        UsedByCount = usedBy.Columns.Count - 1;
        UsesCount = uses.Columns.Count - 1;
        PlaceColumns(usedBy, ReferenceSide.UsedBy, middle);
        PlaceColumns(uses, ReferenceSide.Uses, middle);
        Wire(usedBy, ReferenceSide.UsedBy);
        Wire(uses, ReferenceSide.Uses);
        AddHeadings(middle);
    }

    /// <summary>Headings over the left side, the middle and the right side, a little above the highest card.</summary>
    private void AddHeadings(ReferenceNodeViewModel middle)
    {
        double y = Nodes.Min(static node => node.Y) - HeadingRoom;
        List<ReferenceNodeViewModel> left = [.. Nodes.Where(static node => node.Side == ReferenceSide.UsedBy)];
        double leftX = left.Count == 0 ? middle.X - ReferenceGraphViewModel.ColumnGap - ReferenceNodeViewModel.FileWidth : left.Min(static node => node.X);
        Headings.Add(new ReferenceHeading(leftX, y, "Used by", $"{UsedByCount}"));
        Headings.Add(new ReferenceHeading(middle.X, y, _graph.FocusPath, ""));
        double rightX = middle.X + middle.Width + ReferenceGraphViewModel.ColumnGap;
        Headings.Add(new ReferenceHeading(rightX, y, "Uses", $"{UsesCount}"));
    }

    /// <summary>The files of one side and their columns (steps from the middle), and the names between them, drawn left to right.</summary>
    private Side Walk(ReferenceSide side, int depth)
    {
        string focus = _graph.Focus;
        Side found = new();
        found.Columns[focus] = 0;
        List<string> frontier = [focus];
        for (int step = 1; step <= depth; step++)
        {
            List<string> next = [];
            foreach (string from in frontier)
            {
                IReadOnlyList<ContentLink> links = side == ReferenceSide.Uses ? _index.GetUses(from) : _index.GetUsers(from);
                foreach (ContentLink link in links)
                {
                    string other = side == ReferenceSide.Uses ? link.To : link.From;
                    if (other == focus || !_graph.Shows(link) || !_graph.Shows(other))
                    {
                        continue;
                    }

                    found.Names.Add((from, other, link));
                    if (found.Columns.TryAdd(other, step))
                    {
                        next.Add(other);
                    }
                }
            }

            frontier = next;
        }

        // A file named by a file further out moves on past it, so wires run outward; names that close a loop are left out of it.
        found.Columns.Clear();
        foreach ((string file, int column) in OrderLongest(focus, found.Names))
        {
            found.Columns[file] = column;
        }

        return found;
    }

    /// <summary>
    /// Each file's column as the longest run of names from the middle to it: names walked depth first, a name back to a file still
    /// being walked (a loop) left out, then the files taken in topological order.
    /// </summary>
    private static List<(string File, int Column)> OrderLongest(string focus, List<(string From, string Other, ContentLink Link)> names)
    {
        Dictionary<string, List<string>> next = new(StringComparer.Ordinal);
        foreach ((string from, string other, ContentLink _) in names)
        {
            if (!next.TryGetValue(from, out List<string>? list))
            {
                list = [];
                next.Add(from, list);
            }

            if (!list.Contains(other))
            {
                list.Add(other);
            }
        }

        List<string> finished = [];
        HashSet<string> walking = new(StringComparer.Ordinal);
        HashSet<string> done = new(StringComparer.Ordinal);
        HashSet<(string, string)> loops = [];
        Stack<(string File, int Next)> stack = new();
        stack.Push((focus, 0));
        walking.Add(focus);
        while (stack.Count > 0)
        {
            (string file, int index) = stack.Pop();
            List<string> after = next.GetValueOrDefault(file) ?? [];
            if (index < after.Count)
            {
                stack.Push((file, index + 1));
                string other = after[index];
                if (walking.Contains(other))
                {
                    loops.Add((file, other));
                }
                else if (done.Add(other))
                {
                    walking.Add(other);
                    stack.Push((other, 0));
                }

                continue;
            }

            walking.Remove(file);
            finished.Add(file);
        }

        Dictionary<string, int> columns = new(StringComparer.Ordinal) { [focus] = 0 };
        for (int index = finished.Count - 1; index >= 0; index--)
        {
            string file = finished[index];
            int column = columns.GetValueOrDefault(file);
            foreach (string other in next.GetValueOrDefault(file) ?? [])
            {
                if (!loops.Contains((file, other)) && column + 1 > columns.GetValueOrDefault(other))
                {
                    columns[other] = column + 1;
                }
            }
        }

        return [.. columns.Select(static entry => (entry.Key, entry.Value))];
    }

    private void PlaceColumns(Side side, ReferenceSide direction, ReferenceNodeViewModel middle)
    {
        double middleCenter = middle.Y + (middle.Height / 2);
        int farthest = side.Columns.Count == 0 ? 0 : side.Columns.Values.Max();
        for (int step = 1; step <= farthest; step++)
        {
            List<string> files = [.. side.Columns.Where(entry => entry.Value == step).Select(static entry => entry.Key)];
            files.Sort(CompareFiles);
            int column = step * (int)direction;
            List<ReferenceNodeViewModel> cards = files.Count > ReferenceGraphViewModel.GroupAbove ? CreateGroups(files, direction, column) : CreateFiles(files, direction, column);
            double width = cards.Count == 0 ? ReferenceNodeViewModel.FileWidth : cards.Max(static card => card.Width);
            double x = GetColumnX(direction, step, width);
            double height = cards.Sum(static card => card.Height) + (Math.Max(cards.Count - 1, 0) * ReferenceGraphViewModel.CardGap);
            double y = middleCenter - (height / 2);
            foreach (ReferenceNodeViewModel card in cards)
            {
                card.X = direction == ReferenceSide.UsedBy ? x + width - card.Width : x;
                card.Y = y;
                y += card.Height + ReferenceGraphViewModel.CardGap;
                Nodes.Add(card);
            }
        }
    }

    /// <summary>The left edge of a column: the middle card at 0, each step out a column and a gap further.</summary>
    private static double GetColumnX(ReferenceSide direction, int step, double width)
    {
        double stride = ReferenceNodeViewModel.WideWidth + ReferenceGraphViewModel.ColumnGap;
        if (direction == ReferenceSide.Uses)
        {
            return ReferenceNodeViewModel.WideWidth + ReferenceGraphViewModel.ColumnGap + ((step - 1) * stride);
        }

        return -ReferenceGraphViewModel.ColumnGap - ((step - 1) * stride) - width;
    }

    private List<ReferenceNodeViewModel> CreateFiles(List<string> files, ReferenceSide side, int column)
    {
        List<ReferenceNodeViewModel> cards = [];
        foreach (string path in files)
        {
            ReferenceNodeViewModel card = CreateFile(path, side, column);
            _anchors[Anchor(side, path)] = (card, -1);
            cards.Add(card);
        }

        return cards;
    }

    private List<ReferenceNodeViewModel> CreateGroups(List<string> files, ReferenceSide side, int column)
    {
        List<ReferenceNodeViewModel> cards = [];
        foreach (IGrouping<int, string> category in files.GroupBy(static path => GetCategory(path)))
        {
            AssetFilter? filter = category.Key < AssetTypes.Filters.Count ? AssetTypes.Filters[category.Key] : null;
            AssetType type = filter?.Types.FirstOrDefault() ?? AssetTypes.Other;
            string name = filter?.Label ?? AssetTypes.Other.Name;
            List<ReferenceRowViewModel> rows = [];
            foreach (string path in category)
            {
                AssetType fileType = AssetTypes.Find(path);
                rows.Add(new ReferenceRowViewModel(path, ReferenceGraphViewModel.GetName(path), fileType, ReferenceGraphViewModel.GetFolder(path)));
            }

            List<ReferenceChip> chips = [];
            foreach (IGrouping<(AssetType Type, string Label), ReferenceRowViewModel> kind in rows.GroupBy(row => (row.Type, GetChipKind(row))))
            {
                chips.Add(new ReferenceChip(kind.Key.Type, kind.Key.Label, kind.Count()));
            }

            string key = $"{(int)side}|{column}|{name}";
            bool open = rows.Count <= ReferenceGraphViewModel.OpenGroupUpTo;
            if (_graph.IsToggled(key))
            {
                open = !open;
            }

            ReferenceNodeViewModel group = new(key, type, name, rows, chips, open, side, column);
            for (int index = 0; index < rows.Count; index++)
            {
                _anchors[Anchor(side, rows[index].Path)] = (group, open ? index : -1);
            }

            cards.Add(group);
        }

        return cards;
    }

    private ReferenceNodeViewModel CreateFile(string path, ReferenceSide side, int column)
    {
        AssetType type = AssetTypes.Find(path);
        string kind = _graph.GetKind(path, type);
        string folder = ReferenceGraphViewModel.GetFolder(path);
        string line = _index.GetId(path) ?? DescribeCounts(path);
        string key = side == ReferenceSide.Focus ? "focus" : Anchor(side, path);
        string? thumbnail = null;
        IReadOnlyList<Core.Flows.CanvasBox> preview = [];
        if (side == ReferenceSide.Focus)
        {
            preview = _graph.ReadFlowPreview(path);
            if (type == AssetTypes.Texture && _index.GetFullPath(path) is { } fullPath && IsDrawnImage(path))
            {
                thumbnail = fullPath;
            }
        }

        return new ReferenceNodeViewModel(key, path, ReferenceGraphViewModel.GetName(path), type, kind, folder, line, side, column)
        {
            IsMissing = !_index.Exists(path),
            Thumbnail = thumbnail,
            PreviewBoxes = preview,
        };
    }

    private string DescribeCounts(string path)
    {
        int users = _index.GetUsers(path).Select(static link => link.From).Distinct(StringComparer.Ordinal).Count();
        int uses = _index.GetUses(path).Select(static link => link.To).Distinct(StringComparer.Ordinal).Count();
        return $"Used by {users} · uses {uses}";
    }

    /// <summary>The wires of a side: one for every pair of cards (or rows) joined, however often the one names the other.</summary>
    private void Wire(Side side, ReferenceSide direction)
    {
        Dictionary<(ReferenceNodeViewModel, int, ReferenceNodeViewModel, int), List<ContentLink>> joined = [];
        foreach ((string from, string other, ContentLink link) in side.Names)
        {
            string left = direction == ReferenceSide.Uses ? from : other;
            string right = direction == ReferenceSide.Uses ? other : from;
            if (Find(direction, left) is not { } start || Find(direction, right) is not { } end)
            {
                continue;
            }

            int endRow = -1;
            (ReferenceNodeViewModel, int, ReferenceNodeViewModel, int) pair = (start.Node, start.Row, end.Node, endRow);
            if (start.Node == end.Node)
            {
                continue;
            }

            if (!joined.TryGetValue(pair, out List<ContentLink>? links))
            {
                links = [];
                joined.Add(pair, links);
            }

            links.Add(link);
        }

        foreach (((ReferenceNodeViewModel from, int fromRow, ReferenceNodeViewModel to, int toRow), List<ContentLink> links) in joined)
        {
            ContentLink first = links[0];
            ContentLinkKind kind = links.Any(static link => link.Kind == ContentLinkKind.Path) ? ContentLinkKind.Path : first.Kind;
            string label = DescribeWire(from, fromRow, to, links, kind);
            Links.Add(new ReferenceLinkViewModel(from, fromRow, to, toRow, kind, label));
        }
    }

    /// <summary>A wire's label: where the file is named (or the id it is named by) and how often; none for a wire into or out of a group's card.</summary>
    private string DescribeWire(ReferenceNodeViewModel from, int fromRow, ReferenceNodeViewModel to, List<ContentLink> links, ContentLinkKind kind)
    {
        if (to.IsGroup || (from.IsGroup && fromRow < 0))
        {
            return "";
        }

        ContentLink first = links[0];
        string label = Shorten(first.Where);
        if (kind == ContentLinkKind.Id && _index.GetId(first.To) is { } id)
        {
            label = id;
        }

        return links.Count > 1 ? $"{label} · {links.Count}" : label;
    }

    /// <summary>Where on a wire: the first and last steps (the entity or node, and the property), the whole of it in the side column.</summary>
    private static string Shorten(string where)
    {
        string[] steps = where.Split(ContentNames.Separator);
        if (steps.Length <= 2)
        {
            return where;
        }

        return steps[0] + ContentNames.Separator + steps[^1];
    }

    private (ReferenceNodeViewModel Node, int Row)? Find(ReferenceSide side, string path)
    {
        if (path == _graph.Focus)
        {
            return _anchors[Anchor(ReferenceSide.Focus, path)];
        }

        return _anchors.TryGetValue(Anchor(side, path), out (ReferenceNodeViewModel Node, int Row) found) ? found : null;
    }

    private static string Anchor(ReferenceSide side, string path) => $"{(int)side}|{path}";

    /// <summary>The index of the content drawer's category the file is in (past All), or one past the last for none.</summary>
    private static int GetCategory(string path)
    {
        AssetType type = AssetTypes.Find(path);
        for (int index = 1; index < AssetTypes.Filters.Count; index++)
        {
            if (AssetTypes.Filters[index].Types.Contains(type))
            {
                return index;
            }
        }

        return AssetTypes.Filters.Count;
    }

    /// <summary>Orders a column by category, then by kind as the drawer lists them, then by name.</summary>
    private static int CompareFiles(string first, string second)
    {
        int byCategory = GetCategory(first).CompareTo(GetCategory(second));
        if (byCategory != 0)
        {
            return byCategory;
        }

        int byType = IndexOfType(first).CompareTo(IndexOfType(second));
        if (byType != 0)
        {
            return byType;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(ReferenceGraphViewModel.GetName(first), ReferenceGraphViewModel.GetName(second));
    }

    private static int IndexOfType(string path)
    {
        AssetType type = AssetTypes.Find(path);
        int index = 0;
        foreach (AssetType file in AssetTypes.Files)
        {
            if (file == type)
            {
                return index;
            }

            index++;
        }

        return index;
    }

    /// <summary>What a folded group's chip calls a file's kind: a data asset's type (<c>Item</c>), else its type's name.</summary>
    private string GetChipKind(ReferenceRowViewModel row)
    {
        if (!_chipKinds.TryGetValue(row.Path, out string? kind))
        {
            kind = _graph.GetKind(row.Path, row.Type);
            _chipKinds.Add(row.Path, kind);
        }

        return kind;
    }

    private static bool IsDrawnImage(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase) || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) || extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>One side's files by column and the names between them, each as (the file walked from, the file beside it, the name).</summary>
    private sealed class Side
    {
        public Dictionary<string, int> Columns { get; } = new(StringComparer.Ordinal);

        public List<(string From, string Other, ContentLink Link)> Names { get; } = [];
    }
}
