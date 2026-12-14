using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Data;
using FlickerVoid.EditorLegacy.Core.Flows;
using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EditorLegacy.Core.Menus;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Runtime.Data;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>
/// The setup editor's Pose graph view (board 11): the setup's nodes and wires on an endless canvas, moved, wired, added from the
/// Nodes dock and removed, notes beside them; the selected node's values, pin sources and where it runs for the Node tab; and, live,
/// what each node did, its cost and readings, the wires that flowed and the pose pinned on a wire. Each edit changes the setup in
/// place and is reported to the edited action.
/// </summary>
public sealed partial class SetupGraphViewModel : ObservableObject, ICanvasGraph
{
    /// <summary>The mask choice that runs a node on every joint.</summary>
    public const string AllJoints = "All joints";

    private const int FreeSpotTries = 60;

    private const double FreeSpotStep = 20;

    private const double FreeSpotRoom = 16;

    /// <summary>How near a pin's dot, in canvas units, a point still finds it.</summary>
    public const double PinRadius = 10;

    private const string OutputType = "output";

    /// <summary>The gap between a node and the next one along a chain.</summary>
    private const double NodeSpacing = 54;

    /// <summary>How many points along a wire are tried when finding the wire at a point.</summary>

    private static readonly string[] s_canvasProperties = ["id", "x", "y"];
    private const string MaskProperty = "mask";

    private static readonly string[] s_runsProperties = [MaskProperty, "farthestLod", "skipOffScreen"];
    private static readonly SetupNodeCategory[] s_dockOrder =
        [SetupNodeCategory.Combine, SetupNodeCategory.Sample, SetupNodeCategory.Modify, SetupNodeCategory.Shape, SetupNodeCategory.Values];

    private readonly PoseGraphFile _setup;
    private readonly DataTypes _types;
    private readonly Action _edited;
    private readonly FindContentFiles? _files;
    private readonly ISetupAssets? _assets;
    private readonly Dictionary<Type, string> _typeNames = [];
    private readonly Dictionary<string, Type> _nodeTypes = new(StringComparer.Ordinal);
    private readonly List<SetupNodeType> _allTypes = [];
    private LiveFrame? _live;
    private double _viewWidth;
    private double _viewHeight;
    private Func<GraphNode, string> _problems = static _ => "";
    private Func<GraphNode, bool> _lit = static _ => false;

    /// <param name="setup">The setup file, edited in place.</param>
    /// <param name="types">The data types the setup's nodes are registered in.</param>
    /// <param name="edited">Told after each edit.</param>
    /// <param name="files">The content's files, for the node forms' file pickers.</param>
    /// <param name="assets">The content's animation assets: blend spaces give their axes' pins, the skeleton its masks.</param>
    public SetupGraphViewModel(PoseGraphFile setup, DataTypes types, Action edited, FindContentFiles? files = null, ISetupAssets? assets = null)
    {
        _setup = setup;
        _types = types;
        _edited = () =>
        {
            edited();
            Changed?.Invoke();
        };
        _files = files;
        _assets = assets;
        JsonTypeInfo nodeType = types.Options.GetTypeInfo(typeof(GraphNode));
        foreach (JsonDerivedType derived in nodeType.PolymorphismOptions?.DerivedTypes ?? [])
        {
            string name = derived.TypeDiscriminator?.ToString() ?? derived.DerivedType.Name;
            _typeNames[derived.DerivedType] = name;
            _nodeTypes[name] = derived.DerivedType;
            if (name != OutputType)
            {
                SetupNodeLook look = SetupNodeLook.Find(name);
                _allTypes.Add(new SetupNodeType(name, look));
            }
        }

        Categories = [.. s_dockOrder.Select(category => new SetupNodeCategoryChip(category, _allTypes.Count(type => type.Category == category)))];
        Reload();
        Category = SetupNodeCategory.Combine;
        ListTypes();
    }

    public event Action? BoxesChanged;

    /// <summary>Raised after each edit of the graph and each reload.</summary>
    public event Action? Changed;

    /// <summary>Raised with the id of the node whose pose is pinned on its wire, or null when none is.</summary>
    public event Action<string?>? WatchedChanged;

    public FlowCanvasView View { get; } = new();

    public ObservableCollection<SetupGraphNode> Nodes { get; } = [];

    public ObservableCollection<SetupGraphWire> Wires { get; } = [];

    public ObservableCollection<SetupCommentNode> Comments { get; } = [];

    public IEnumerable<CanvasBox> Boxes => Nodes.Select(static node => new CanvasBox(node.X, node.Y, SetupGraphNode.Width, node.Height, node.IsSelected));

    [ObservableProperty]
    public partial SetupGraphMode Mode { get; set; }

    public bool IsFlow
    {
        get => Mode == SetupGraphMode.Flow;
        set => SetMode(value, SetupGraphMode.Flow);
    }

    public bool IsCost
    {
        get => Mode == SetupGraphMode.Cost;
        set => SetMode(value, SetupGraphMode.Cost);
    }

    public bool IsLod
    {
        get => Mode == SetupGraphMode.Lod;
        set => SetMode(value, SetupGraphMode.Lod);
    }

    /// <summary>Whether a live frame is shown.</summary>
    public bool IsLive => _live?.Graph is not null;

    /// <summary>The pose pinned on a wire, or null.</summary>
    [ObservableProperty]
    public partial SetupWatchedPose? Watched { get; private set; }

    /// <summary>The node the Node tab shows; one of the selected ones.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNode), nameof(NodeTitle), nameof(NodeCategory), nameof(NodeIcon), nameof(NodeKind), nameof(HasRuns))]
    [NotifyPropertyChangedFor(nameof(RunsMask), nameof(RunsFarthestLod), nameof(RunsSkipOffScreen), nameof(MaskChoices))]
    [NotifyPropertyChangedFor(nameof(HasBlendMask), nameof(BlendMask), nameof(BlendMaskChoices))]
    public partial SetupGraphNode? Selected { get; private set; }

    public bool HasNode => Selected is not null;

    /// <summary>The node under the pointer, or null.</summary>
    [ObservableProperty]
    public partial SetupGraphNode? Hovered { get; private set; }

    public string NodeTitle => Selected?.Title ?? "";

    public string NodeCategory => Selected?.Category.ToString() ?? "";

    public string NodeIcon => Selected?.Icon ?? "";

    public string NodeKind => Selected?.Kind ?? "";

    /// <summary>The selected node's own values, without its place, its pins' constants and where it runs.</summary>
    [ObservableProperty]
    public partial DataObjectViewModel? Form { get; private set; }

    /// <summary>What feeds each value pin of the selected node.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SetupPinSource> PinSources { get; private set; } = [];

    /// <summary>Whether the selected node changes a pose by rule, which a mask, a level of detail and being off screen may hold back.</summary>
    public bool HasRuns => Selected?.Node is ProceduralNode;

    /// <summary><see cref="AllJoints"/>, then the masks of the setup's skeleton.</summary>
    public IReadOnlyList<string> MaskChoices => [AllJoints, .. BlendMaskChoices];

    /// <summary>Whether the selected node lays its layer on by a mask of the skeleton.</summary>
    public bool HasBlendMask => Selected?.Node is BlendByMaskNode;

    /// <summary>The masks of the setup's skeleton.</summary>
    public IReadOnlyList<string> BlendMaskChoices => _assets?.GetMasks(_setup.Skeleton) ?? [];

    /// <summary>The mask the selected blend by mask lays its layer on by.</summary>
    public string? BlendMask
    {
        get => (Selected?.Node as BlendByMaskNode)?.Mask;
        set
        {
            if (Selected?.Node is BlendByMaskNode node && value is not null && node.Mask != value)
            {
                node.Mask = value;
                OnPropertyChanged();
                ShowNodes();
                _edited();
            }
        }
    }

    /// <summary>The joints the selected node changes: <see cref="AllJoints"/> or a mask of the skeleton.</summary>
    public string RunsMask
    {
        get => Procedural is { Mask.Length: > 0 } node ? node.Mask : AllJoints;
        set
        {
            string mask = value == AllJoints ? "" : value ?? "";
            if (Procedural is { } node && node.Mask != mask)
            {
                node.Mask = mask;
                RunsChanged();
            }
        }
    }

    /// <summary>The farthest level of detail, 0 to 3, the selected node runs at.</summary>
    public int RunsFarthestLod
    {
        get => Procedural?.FarthestLod ?? PoseGraph.LodCount - 1;
        set
        {
            int lod = Math.Clamp(value, 0, PoseGraph.LodCount - 1);
            if (Procedural is { } node && node.FarthestLod != lod)
            {
                node.FarthestLod = lod;
                RunsChanged();
            }
        }
    }

    public bool RunsSkipOffScreen
    {
        get => Procedural?.SkipOffScreen ?? false;
        set
        {
            if (Procedural is { } node && node.SkipOffScreen != value)
            {
                node.SkipOffScreen = value;
                RunsChanged();
            }
        }
    }

    /// <summary>Whether the selected node has a report on the frame shown live.</summary>
    [ObservableProperty]
    public partial bool IsSelectedLive { get; private set; }

    /// <summary>Where the selected node runs in the graph's order, such as "5 of 9", while live.</summary>
    [ObservableProperty]
    public partial string CompiledOrder { get; private set; } = "";

    [ObservableProperty]
    public partial string CompiledWrites { get; private set; } = "";

    [ObservableProperty]
    public partial string CompiledCost { get; private set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<NodeReading> LiveReadings { get; private set; } = [];

    public IReadOnlyList<SetupNodeCategoryChip> Categories { get; }

    /// <summary>The category the Nodes dock lists.</summary>
    [ObservableProperty]
    public partial SetupNodeCategory Category { get; set; }

    /// <summary>Words the node types listed must hold; while set, the dock lists them from every category.</summary>
    [ObservableProperty]
    public partial string NodeSearch { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<SetupNodeType> NodeTypes { get; private set; } = [];

    /// <summary>The node type chosen in the dock, which the Add tool adds.</summary>
    [ObservableProperty]
    public partial SetupNodeType? ChosenType { get; set; }

    private ProceduralNode? Procedural => Selected?.Node as ProceduralNode;

    public SetupGraphNode? Find(string id) => Nodes.FirstOrDefault(node => node.Id == id);

    /// <summary>Selects the node alone, or nothing.</summary>
    public void Select(SetupGraphNode? node)
    {
        foreach (SetupGraphNode other in Nodes)
        {
            other.IsSelected = other == node;
        }

        foreach (SetupGraphWire wire in Wires)
        {
            wire.IsSelected = false;
        }

        Selected = node;
        BoxesChanged?.Invoke();
    }

    /// <summary>Adds the node to the selection, or takes it out, keeping the rest.</summary>
    public void ToggleSelected(SetupGraphNode node)
    {
        node.IsSelected = !node.IsSelected;
        Selected = node.IsSelected ? node : Nodes.FirstOrDefault(static other => other.IsSelected);
        BoxesChanged?.Invoke();
    }

    /// <summary>Shows a node of the selection in the Node tab, keeping the rest selected, so a press on one moves them all.</summary>
    public void ShowInTab(SetupGraphNode node)
    {
        if (node.IsSelected)
        {
            Selected = node;
        }
    }

    /// <summary>Selects the wire alone, which Delete removes.</summary>
    public void SelectWire(SetupGraphWire wire)
    {
        Select(null);
        wire.IsSelected = true;
    }

    /// <summary>Selects the nodes whose boxes lie within the canvas rectangle.</summary>
    public void SelectIn(double left, double top, double right, double bottom)
    {
        SetupGraphNode? first = null;
        foreach (SetupGraphNode node in Nodes)
        {
            bool inside = node.X >= left && node.Y >= top && node.X + SetupGraphNode.Width <= right && node.Y + node.Height <= bottom;
            node.IsSelected = inside;
            if (inside)
            {
                first ??= node;
            }
        }

        Selected = first;
        BoxesChanged?.Invoke();
    }

    /// <summary>Moves the selected nodes by the canvas distance; one undo step per move, on <see cref="EndMove"/>.</summary>
    public void MoveSelected(double dx, double dy)
    {
        foreach (SetupGraphNode node in Nodes.Where(static node => node.IsSelected))
        {
            node.MoveTo(node.X + dx, node.Y + dy);
        }

        Relayout();
    }

    public void EndMove() => _edited();

    /// <summary>Adds a node of the registered type at the canvas point, named by its type and a free number, and selects it.</summary>
    public SetupGraphNode AddNode(string type, double x, double y)
    {
        SetupGraphNode added = Create(type, x, y, SetupNodeLook.Find(type).Title);
        Select(added);
        _edited();
        return added;
    }

    /// <summary>
    /// Adds a node of the type where the output stands, on the pose wire into the output, and moves the output a place right; set
    /// fills the node's settings first. One edit; with no wire into the output the node stands there unwired.
    /// </summary>
    public SetupGraphNode AddBeforeOutput(string type, Action<GraphNode>? set = null)
    {
        SetupGraphNode? output = Nodes.FirstOrDefault(static node => node.Node is OutputNode);
        double x = output?.X ?? 0;
        double y = output?.Y ?? 0;
        SetupGraphNode added = Create(type, x, y, SetupNodeLook.Find(type).Title);
        set?.Invoke(added.Node);
        if (output is not null)
        {
            output.MoveTo(x + SetupGraphNode.Width + NodeSpacing, y);
            GraphLink? into = _setup.Links.FirstOrDefault(link => link.To == output.Id);
            string pose = added.AllPins.FirstOrDefault(static pin => pin.Kind == PinKind.Pose).Name ?? "";
            if (into is not null && pose.Length > 0)
            {
                _setup.Links.Remove(into);
                _setup.Links.Add(new GraphLink { From = into.From, To = added.Id, Input = pose });
                _setup.Links.Add(new GraphLink { From = added.Id, To = output.Id, Input = into.Input });
            }
        }

        Relink();
        added.Problem = _problems(added.Node);
        added.IsLit = _lit(added.Node);
        Select(added);
        _edited();
        return added;
    }

    /// <summary>Marks each node with what the check finds wrong with it, such as a limb the character has not, now and after each reload; empty for nothing.</summary>
    public void MarkProblems(Func<GraphNode, string> problems)
    {
        _problems = problems;
        foreach (SetupGraphNode node in Nodes)
        {
            node.Problem = problems(node.Node);
        }
    }

    /// <summary>Lights the nodes the light falls on, and keeps lighting them as nodes come and go.</summary>
    public void LightNodes(Func<GraphNode, bool> lit)
    {
        _lit = lit;
        foreach (SetupGraphNode node in Nodes)
        {
            node.IsLit = lit(node.Node);
        }
    }

    /// <summary>Takes the node at the canvas point as the one under the pointer, or none.</summary>
    public void Hover(double x, double y) => Hovered = FindAt(x, y);

    /// <summary>Takes the pointer off the graph.</summary>
    public void Unhover() => Hovered = null;

    /// <summary>Adds a node of the type with its header's middle at the middle of the view, or below it, clear of the other nodes and the pinned pose, as a double-click in the Nodes dock does.</summary>
    public SetupGraphNode AddInView(string type)
    {
        FlowPoint middle = View.ToCanvas(_viewWidth / 2, _viewHeight / 2);
        double x = Math.Round(middle.X - (SetupGraphNode.Width / 2));
        double y = Math.Round(middle.Y - (SetupGraphNode.HeaderHeight / 2));
        SetupGraphNode added = AddNode(type, x, y);
        for (int tries = 0; tries < FreeSpotTries && IsCrowded(added); tries++)
        {
            added.MoveTo(added.X, added.Y + FreeSpotStep);
        }

        Relayout();
        return added;
    }

    /// <summary>Tells the size of the view the canvas is drawn in, in screen units, for <see cref="AddInView"/>.</summary>
    public void SetViewSize(double width, double height)
    {
        _viewWidth = width;
        _viewHeight = height;
    }

    /// <summary>Adds a node of the type chosen in the Nodes dock at the canvas point; null when none is chosen.</summary>
    public SetupGraphNode? AddChosen(double x, double y) => ChosenType is { } chosen ? AddNode(chosen.Type, x, y) : null;

    /// <summary>The Add menu's choices at a canvas point: a node of each type, grouped by category.</summary>
    public IReadOnlyList<MenuChoice> GetAddChoices(double x, double y)
    {
        List<MenuChoice> choices = [];
        foreach (SetupNodeCategory category in s_dockOrder)
        {
            foreach (SetupNodeType type in _allTypes.Where(type => type.Category == category))
            {
                choices.Add(new MenuChoice(type.Title, () => AddNode(type.Type, x, y), category.ToString(), type.Icon));
            }
        }

        return choices;
    }

    /// <summary>Removes the node with every wire to or from it; the output stays.</summary>
    public void Remove(SetupGraphNode node)
    {
        if (!RemoveNode(node))
        {
            return;
        }

        Relink();
        _edited();
    }

    /// <summary>Removes the selected nodes, or the selected wire.</summary>
    [RelayCommand]
    public void RemoveSelected()
    {
        if (Wires.FirstOrDefault(static wire => wire.IsSelected) is { } wire)
        {
            Disconnect(wire);
            return;
        }

        bool removed = false;
        foreach (SetupGraphNode node in Nodes.Where(static node => node.IsSelected).ToList())
        {
            removed |= RemoveNode(node);
        }

        if (removed)
        {
            Relink();
            _edited();
        }
    }

    /// <summary>
    /// Wires the output of <paramref name="from"/> to the input pin of <paramref name="to"/>, in place of the wire that met it: refused
    /// from the output node, into its own node, between kinds of pin that differ, or where it would close a loop.
    /// </summary>
    public bool Connect(SetupGraphNode from, SetupGraphNode to, string input)
    {
        if (from == to || from.Output is null || !to.AllPins.Any(pin => pin.Name == input))
        {
            return false;
        }

        GraphPin pin = to.AllPins.First(pin => pin.Name == input);
        if (pin.Kind != from.Node.Output || Reaches(to.Id, from.Id))
        {
            return false;
        }

        _setup.Links.RemoveAll(link => link.To == to.Id && link.Input == input);
        _setup.Links.Add(new GraphLink { From = from.Id, To = to.Id, Input = input });
        Relink();
        _edited();
        return true;
    }

    public void Disconnect(SetupGraphWire wire)
    {
        if (_setup.Links.Remove(wire.Link))
        {
            Relink();
            _edited();
        }
    }

    /// <summary>The node whose box holds the canvas point, the topmost first, or null.</summary>
    public SetupGraphNode? FindAt(double x, double y)
    {
        for (int index = Nodes.Count - 1; index >= 0; index--)
        {
            SetupGraphNode node = Nodes[index];
            if (x >= node.X && x <= node.X + SetupGraphNode.Width && y >= node.Y && y <= node.Y + node.Height)
            {
                return node;
            }
        }

        return null;
    }

    /// <summary>The pin whose dot is within <paramref name="radius"/> of the canvas point, the nearest first.</summary>
    public SetupGraphPin? FindPin(double x, double y, double radius = PinRadius)
    {
        SetupGraphPin? nearest = null;
        double best = radius * radius;
        foreach (SetupGraphNode node in Nodes)
        {
            IEnumerable<SetupGraphPin> pins = node.Output is { } output ? node.Inputs.Append(output) : node.Inputs;
            foreach (SetupGraphPin pin in pins)
            {
                double dx = pin.Point.X - x;
                double dy = pin.Point.Y - y;
                double distance = (dx * dx) + (dy * dy);
                if (distance <= best)
                {
                    best = distance;
                    nearest = pin;
                }
            }
        }

        return nearest;
    }

    /// <summary>The wire passing within <paramref name="radius"/> of the canvas point, or null.</summary>
    public SetupGraphWire? FindWire(double x, double y, double radius = 6)
    {
        foreach (SetupGraphWire wire in Wires)
        {
            if (SetupWireSegment.IsNear(wire.Start, wire.End, x, y, radius))
            {
                return wire;
            }
        }

        return null;
    }

    /// <summary>Shows every node, or the selected ones, whole in a view of the given size.</summary>
    public void FrameSelected(double width, double height)
    {
        List<SetupGraphNode> framed = [.. Nodes.Where(static node => node.IsSelected)];
        if (framed.Count == 0)
        {
            framed.AddRange(Nodes);
        }

        if (framed.Count == 0)
        {
            return;
        }

        double minX = framed.Min(static node => node.X);
        double minY = framed.Min(static node => node.Y);
        double maxX = framed.Max(static node => node.X + SetupGraphNode.Width);
        double maxY = framed.Max(static node => node.Y + node.Height);
        View.Frame(minX - 40, minY - 40, maxX + 40, maxY + 40, width, height);
    }

    /// <summary>Adds an empty note at the canvas point.</summary>
    public void AddComment(double x, double y)
    {
        SetupComment comment = new() { X = (float)x, Y = (float)y };
        _setup.Comments.Add(comment);
        Comments.Add(new SetupCommentNode(comment, _edited));
        _edited();
    }

    /// <summary>Moves the note to the canvas point; one undo step per move, on <see cref="EndMove"/>.</summary>
    public void MoveComment(SetupCommentNode comment, double x, double y) => comment.MoveTo(x, y);

    public void Remove(SetupCommentNode comment)
    {
        if (_setup.Comments.Remove(comment.Comment))
        {
            Comments.Remove(comment);
            _edited();
        }
    }

    /// <summary>Pins the node's pose on its wire, in place of the one pinned; null unpins it.</summary>
    public void Watch(SetupGraphNode? node)
    {
        if (Watched?.Node == node)
        {
            return;
        }

        if (Watched is { } old)
        {
            old.Node.IsWatched = false;
        }

        Watched = node is null ? null : new SetupWatchedPose(node);
        if (node is not null)
        {
            node.IsWatched = true;
            PlaceWatched(true);
        }

        WatchedChanged?.Invoke(node?.Id);
    }

    /// <summary>Moves the pinned pose's card to the canvas point.</summary>
    public void MoveWatched(double x, double y)
    {
        if (Watched is { } watched)
        {
            watched.X = x;
            watched.Y = y;
        }
    }

    /// <summary>Lights what the frame's graph did, or, with no frame or no graph in it, shows the nodes as they are set.</summary>
    public void ShowLive(LiveFrame? frame)
    {
        _live = frame?.Graph is null ? null : frame;
        OnPropertyChanged(nameof(IsLive));
        ShowNodes();
        if (Watched is { } watched)
        {
            watched.Pose = _live?.Graph?.Watched;
        }
    }

    /// <summary>The selected node's title and what it does on the frame, for the live status line.</summary>
    public string Describe(LiveFrame frame)
    {
        if (Selected is not { } node || frame.Graph?.Nodes.GetValueOrDefault(node.Id) is not { } report)
        {
            return "";
        }

        if (!report.Ran)
        {
            return $", {node.Title}: idle";
        }

        return report.Summary.Length == 0 ? $", {node.Title}" : $", {node.Title}: {report.Summary}";
    }

    /// <summary>Reads the setup again after a change made elsewhere, such as an undo, keeping what was selected where it still is.</summary>
    public void Reload()
    {
        string? selected = Selected?.Id;
        string? watched = Watched?.Node.Id;
        Nodes.Clear();
        foreach (GraphNode node in _setup.Nodes)
        {
            string type = _typeNames.GetValueOrDefault(node.GetType()) ?? node.GetType().Name;
            Nodes.Add(new SetupGraphNode(node, type));
        }

        Comments.Clear();
        foreach (SetupComment comment in _setup.Comments)
        {
            Comments.Add(new SetupCommentNode(comment, _edited));
        }

        Relink();
        foreach (SetupGraphNode node in Nodes)
        {
            node.Problem = _problems(node.Node);
            node.IsLit = _lit(node.Node);
        }

        SetupGraphNode? kept = selected is null ? null : Find(selected);
        Select(kept);
        Watched = null;
        Watch(watched is null ? null : Find(watched));
        Changed?.Invoke();
    }

    partial void OnModeChanged(SetupGraphMode value)
    {
        OnPropertyChanged(nameof(IsFlow));
        OnPropertyChanged(nameof(IsCost));
        OnPropertyChanged(nameof(IsLod));
        ShowNodes();
    }

    partial void OnSelectedChanged(SetupGraphNode? value)
    {
        ShowForm();
        ShowSelectedLive();
    }

    partial void OnCategoryChanged(SetupNodeCategory value) => ListTypes();

    partial void OnNodeSearchChanged(string value) => ListTypes();

    partial void OnChosenTypeChanged(SetupNodeType? oldValue, SetupNodeType? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsChosen = false;
        }

        if (newValue is not null)
        {
            newValue.IsChosen = true;
        }
    }

    private static string Milliseconds(double seconds) => $"{(seconds * 1000).ToString("0.000", CultureInfo.InvariantCulture)} ms";

    /// <summary>Whether the node stands on another, or under the pinned pose's card, with a little room round them.</summary>
    private bool IsCrowded(SetupGraphNode node)
    {
        foreach (SetupGraphNode other in Nodes)
        {
            if (other != node && Overlaps(node, other.X, other.Y, SetupGraphNode.Width, other.Height))
            {
                return true;
            }
        }

        return Watched is { } card && Overlaps(node, card.X, card.Y, SetupWatchedPose.Width, SetupWatchedPose.Height);
    }

    private static bool Overlaps(SetupGraphNode node, double x, double y, double width, double height)
    {
        bool across = node.X < x + width + FreeSpotRoom && x < node.X + SetupGraphNode.Width + FreeSpotRoom;
        bool down = node.Y < y + height + FreeSpotRoom && y < node.Y + node.Height + FreeSpotRoom;
        return across && down;
    }

    private SetupGraphNode Create(string type, double x, double y, string name)
    {
        Type nodeType = _nodeTypes[type];
        JsonTypeInfo typeInfo = _types.Options.GetTypeInfo(nodeType);
        GraphNode node = (GraphNode)typeInfo.CreateObject!();
        node.Id = GetFreeId(name);
        node.X = (float)x;
        node.Y = (float)y;
        _setup.Nodes.Add(node);
        SetupGraphNode created = new(node, type);
        Nodes.Add(created);
        Relink();
        return created;
    }

    /// <summary>The name without spaces, numbered from 2 when a node has it already.</summary>
    private string GetFreeId(string name)
    {
        string root = name.Replace(" ", "", StringComparison.Ordinal);
        string id = root;
        int number = 2;
        while (_setup.Nodes.Any(node => node.Id == id))
        {
            id = $"{root}{number.ToString(CultureInfo.InvariantCulture)}";
            number++;
        }

        return id;
    }

    private bool RemoveNode(SetupGraphNode node)
    {
        if (node.Node is OutputNode || !_setup.Nodes.Remove(node.Node))
        {
            return false;
        }

        _setup.Links.RemoveAll(link => link.From == node.Id || link.To == node.Id);
        Nodes.Remove(node);
        if (Watched?.Node == node)
        {
            Watch(null);
        }

        if (Selected == node)
        {
            Select(null);
        }

        return true;
    }

    /// <summary>Whether a wire path leads from the node <paramref name="from"/> on to the node <paramref name="to"/>.</summary>
    private bool Reaches(string from, string to)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        Stack<string> open = new();
        open.Push(from);
        while (open.TryPop(out string? id))
        {
            if (id == to)
            {
                return true;
            }

            if (!seen.Add(id))
            {
                continue;
            }

            foreach (GraphLink link in _setup.Links.Where(link => link.From == id))
            {
                open.Push(link.To);
            }
        }

        return false;
    }

    /// <summary>Lays out every node's pins from its links, makes the wires anew and lights them, and counts the dock's types.</summary>
    private void Relink()
    {
        foreach (SetupGraphNode node in Nodes)
        {
            HashSet<string> linked = [.. _setup.Links.Where(link => link.To == node.Id).Select(static link => link.Input)];
            IReadOnlyList<GraphPin> pins = GetPins(node.Node);
            node.SetPins(pins, linked);
        }

        Wires.Clear();
        foreach (GraphLink link in _setup.Links)
        {
            if (Find(link.From) is { } from && Find(link.To) is { } to && to.FindInput(link.Input) is { } input)
            {
                Wires.Add(new SetupGraphWire(link, from, to, input));
            }
        }

        foreach (SetupNodeType type in _allTypes)
        {
            type.Count = Nodes.Count(node => node.Type == type.Type);
        }

        ShowNodes();
        PlaceWatched(false);
        if (Selected is not null)
        {
            ShowForm();
        }

        BoxesChanged?.Invoke();
    }

    /// <summary>The node's input pins: a blend space's from its axes, kept from its links while it can't be read.</summary>
    private IReadOnlyList<GraphPin> GetPins(GraphNode node)
    {
        IAnimationAssets assets = _assets is null ? NoAssets.Instance : _assets;
        try
        {
            return node.GetInputs(assets);
        }
        catch (InvalidDataException)
        {
            List<GraphPin> pins = [GraphPin.Value("Rate", 1)];
            foreach (GraphLink link in _setup.Links.Where(link => link.To == node.Id && link.Input != "Rate"))
            {
                pins.Add(GraphPin.Value(link.Input));
            }

            return pins;
        }
    }

    /// <summary>Moves the wires and the pinned card after nodes moved.</summary>
    private void Relayout()
    {
        foreach (SetupGraphWire wire in Wires)
        {
            wire.Refresh();
        }

        PlaceWatched(false);
        BoxesChanged?.Invoke();
    }

    /// <summary>Hangs the pinned card from the middle of its node's first wire out; <paramref name="card"/> moves the card under it too.</summary>
    private void PlaceWatched(bool card)
    {
        if (Watched is not { } watched)
        {
            return;
        }

        SetupGraphNode node = watched.Node;
        FlowPoint anchor;
        if (Wires.FirstOrDefault(wire => wire.From == node) is { } wire)
        {
            anchor = wire.Middle;
        }
        else
        {
            FlowPoint output = node.Output?.Point ?? new FlowPoint(node.X + SetupGraphNode.Width, node.Y);
            anchor = new FlowPoint(output.X + 40, output.Y);
        }

        FlowPoint moved = new(anchor.X - watched.Anchor.X, anchor.Y - watched.Anchor.Y);
        bool first = watched.Anchor == default;
        watched.Anchor = anchor;
        if (card || first)
        {
            watched.X = anchor.X - (SetupWatchedPose.Width / 2);
            watched.Y = anchor.Y + SetupWatchedPose.Drop;
        }
        else
        {
            watched.X += moved.X;
            watched.Y += moved.Y;
        }
    }

    private void ShowNodes()
    {
        LiveGraph? graph = _live?.Graph;
        bool live = graph is not null;
        double total = 0;
        if (graph is not null && Nodes.FirstOrDefault(static node => node.Node is OutputNode) is { } output)
        {
            total = graph.Nodes.GetValueOrDefault(output.Id)?.Seconds ?? 0;
        }

        foreach (SetupGraphNode node in Nodes)
        {
            LiveNode? report = graph?.Nodes.GetValueOrDefault(node.Id);
            string machine = DescribeMachine(node);
            node.Show(Mode, report, live, total, machine);
        }

        foreach (SetupGraphWire wire in Wires)
        {
            wire.IsLit = wire.From.Report is { Ran: true } && wire.To.Report is { } to && to.Reads.Contains(wire.Input.Name);
        }

        ShowSelectedLive();
    }

    /// <summary>The state and play of the live machine playing into a scope's node, such as "Move · Locomotion_Lantern".</summary>
    private string DescribeMachine(SetupGraphNode node)
    {
        if (node.Node is not ScopeNode scope || _live is not { } frame)
        {
            return "";
        }

        foreach (LiveMachine machine in frame.Machines)
        {
            if (_setup.Machines.TryGetValue(machine.Name, out SetupMachine? setup) && setup.Scope == scope.Scope)
            {
                return machine.Shown.Length == 0 ? machine.State : $"{machine.State} · {machine.Shown}";
            }
        }

        return "";
    }

    private void ShowSelectedLive()
    {
        LiveGraph? graph = _live?.Graph;
        if (Selected is not { } node || graph?.Nodes.GetValueOrDefault(node.Id) is not { } report)
        {
            IsSelectedLive = false;
            CompiledOrder = "";
            CompiledWrites = "";
            CompiledCost = "";
            LiveReadings = [];
            return;
        }

        IsSelectedLive = true;
        CompiledOrder = report.Order > 0 ? $"{report.Order} of {graph.RunCount}" : "";
        CompiledWrites = node.Node.Output == PinKind.Pose ? $"{report.Writes} joints" : "";
        CompiledCost = report.Seconds > 0 ? Milliseconds(report.Seconds) : "";
        LiveReadings = report.Readings;
    }

    /// <summary>The selected node's form and pin sources, made anew as it or its wires change.</summary>
    private void ShowForm()
    {
        if (Selected is not { } node)
        {
            Form = null;
            PinSources = [];
            return;
        }

        JsonTypeInfo typeInfo = _types.Options.GetTypeInfo(node.Node.GetType());
        List<string> hidden = [.. s_canvasProperties];
        if (node.Node is ProceduralNode)
        {
            hidden.AddRange(s_runsProperties);
        }

        if (node.Node is BlendByMaskNode)
        {
            hidden.Add(MaskProperty);
        }

        List<SetupPinSource> sources = [];
        foreach (GraphPin pin in node.AllPins.Where(static pin => pin.Kind == PinKind.Value))
        {
            JsonPropertyInfo? property = typeInfo.Properties.FirstOrDefault(info => string.Equals(info.Name, pin.Name, StringComparison.OrdinalIgnoreCase));
            if (property is not null)
            {
                hidden.Add(property.Name);
            }

            sources.Add(CreatePinSource(node, pin, property));
        }

        Form = new DataObjectViewModel(node.Look.Title, node.Node, typeInfo, () => FormEdited(node), _files, hidden) { Icon = node.Icon };
        PinSources = sources;
    }

    private SetupPinSource CreatePinSource(SetupGraphNode node, GraphPin pin, JsonPropertyInfo? property)
    {
        List<string> choices = [SetupPinSource.Constant];
        IEnumerable<string> declared = _setup.Parameters.Keys;
        IEnumerable<string> read = _setup.Nodes.OfType<ParameterNode>().Select(static parameter => parameter.Name).Where(static name => name.Length > 0);
        IEnumerable<string> parameters = declared.Union(read, StringComparer.Ordinal);
        choices.AddRange(parameters.Order(StringComparer.Ordinal));
        string source = SetupPinSource.Constant;
        if (_setup.Links.FirstOrDefault(link => link.To == node.Id && link.Input == pin.Name) is { } link && Find(link.From) is { } feeder)
        {
            source = feeder.Title;
            if (!choices.Contains(source))
            {
                choices.Add(source);
            }
        }

        FieldViewModel? field = null;
        if (property is not null)
        {
            ObjectProperty value = new(node.Node, property, () => FormEdited(node));
            field = FieldFactory.Create(value, _files);
        }

        return new SetupPinSource(pin.Name, choices, source, field, choice => ChooseSource(node, pin.Name, choice));
    }

    /// <summary>Feeds the pin its constant (no wire), or a parameter through the parameter node reading it, added beside the node when there is none.</summary>
    private void ChooseSource(SetupGraphNode node, string pin, string source)
    {
        if (source == SetupPinSource.Constant)
        {
            if (_setup.Links.RemoveAll(link => link.To == node.Id && link.Input == pin) > 0)
            {
                Relink();
                _edited();
            }

            return;
        }

        bool parameter = _setup.Parameters.ContainsKey(source) || _setup.Nodes.OfType<ParameterNode>().Any(found => found.Name == source);
        if (!parameter)
        {
            return;
        }

        SetupGraphNode? reader = Nodes.FirstOrDefault(found => found.Node is ParameterNode named && named.Name == source);
        if (reader is null)
        {
            reader = Create("parameter", node.X - SetupGraphNode.Width - 60, node.Y + node.Height + 40, source);
            ((ParameterNode)reader.Node).Name = source;
            if (_setup.Parameters.TryGetValue(source, out SetupParameter? declared))
            {
                ((ParameterNode)reader.Node).Default = declared.Default;
            }

            reader.Retitle();
        }

        Connect(reader, node, pin);
    }

    /// <summary>After an edit in the form: the node's title and line, and its pins and wires anew when its pins changed, as a blend space's do.</summary>
    private void FormEdited(SetupGraphNode node)
    {
        node.Retitle();
        node.Problem = _problems(node.Node);
        node.IsLit = _lit(node.Node);
        IReadOnlyList<GraphPin> pins = GetPins(node.Node);
        if (pins.SequenceEqual(node.AllPins))
        {
            ShowNodes();
        }
        else
        {
            Relink();
        }

        _edited();
    }

    private void RunsChanged()
    {
        OnPropertyChanged(nameof(RunsMask));
        OnPropertyChanged(nameof(RunsFarthestLod));
        OnPropertyChanged(nameof(RunsSkipOffScreen));
        ShowNodes();
        _edited();
    }

    private void ListTypes()
    {
        string search = NodeSearch.Trim();
        foreach (SetupNodeCategoryChip chip in Categories)
        {
            chip.IsChosen = search.Length == 0 && chip.Category == Category;
        }

        IEnumerable<SetupNodeType> listed = search.Length == 0
            ? _allTypes.Where(type => type.Category == Category)
            : _allTypes.Where(type => type.Title.Contains(search, StringComparison.OrdinalIgnoreCase));
        NodeTypes = [.. listed];
    }

    private void SetMode(bool shown, SetupGraphMode mode)
    {
        if (shown)
        {
            Mode = mode;
        }
    }

    /// <summary>No assets: every clip and blend space is missing.</summary>
    private sealed class NoAssets : IAnimationAssets
    {
        public static NoAssets Instance { get; } = new();

        public Clip? FindClip(string path) => null;

        public BlendSpace? FindBlendSpace(string path) => null;
    }
}
