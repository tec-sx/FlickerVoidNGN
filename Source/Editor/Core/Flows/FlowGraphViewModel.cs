using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Menus;
using Straylight.Framework.Flow;

namespace Straylight.Editor.Core.Flows;

/// <summary>
/// A flow graph file on the canvas, edited in place as JSON: nodes added by every kind the game declares, moved, removed and wired
/// output to input, and the selected node's values as fields; <c>edited</c> follows each change. A node's place is kept in the file
/// as its <c>x</c> and <c>y</c>, which the game's flows don't read.
/// </summary>
public sealed partial class FlowGraphViewModel : ObservableObject, ICanvasGraph
{
    /// <summary>How near a pin, in canvas units, a press or a dropped wire still finds it.</summary>
    public const double PinRadius = 14;

    /// <summary>How near a pin, in canvas units, a press starts a wire from it rather than dragging its node.</summary>
    public const double GrabRadius = 18;

    /// <summary>How far outside a node, in canvas units, a dropped wire still lands on it.</summary>
    public const double DropRadius = 32;

    /// <summary>The kinds the Framework's root declares, grouped as Flow in the Add menu; the rest are the game's and its extensions'.</summary>
    private static readonly string[] RootKinds = new string[] { "start", "end", "wait", "waitFor", "branch", "applyEffects" };

    /// <summary>What the canvas sets rather than the fields: the id links name, the kind and the node's place.</summary>
    private static readonly string[] CanvasProperties = new string[] { "id", "type", "x", "y" };

    private readonly JsonObject _file;
    private readonly JsonArray _nodes;
    private readonly JsonArray _links;
    private readonly FlowNodeTypes _types;
    private readonly Action _edited;
    private readonly FindContentFiles? _files;
    private readonly EditorScene? _scene;

    /// <param name="file">The whole file as JSON, edited in place; its <c>nodes</c> and <c>links</c> are made when missing.</param>
    /// <param name="scene">The scene open beside the flow, whose entities a node's field naming one picks from.</param>
    public FlowGraphViewModel(string title, JsonObject file, FlowNodeTypes types, Action edited, FindContentFiles? files = null, EditorScene? scene = null)
    {
        _scene = scene;
        Title = title;
        _file = file;
        _nodes = GetArray(file, "nodes");
        _links = GetArray(file, "links");
        _types = types;
        _edited = edited;
        _files = files;
        List<string> choices = new List<string>();
        for (int index = 0; index < types.Count; index++)
        {
            choices.Add(types.GetName(index));
        }

        NodeChoices = choices;
        foreach (JsonNode? node in _nodes)
        {
            JsonObject? entry = node as JsonObject;
            if (entry is not null)
            {
                Nodes.Add(CreateNode(entry));
            }
        }

        foreach (JsonNode? link in _links)
        {
            JsonObject? entry = link as JsonObject;
            if (entry is null)
            {
                continue;
            }

            FlowLinkViewModel? created = CreateLink(entry);
            if (created is not null)
            {
                Links.Add(created);
            }
        }

        LayOutUnplaced();
        WatchBoxes();
    }

    public event Action? BoxesChanged;

    /// <summary>Raised when something outside the canvas, such as the node list, wants the selected node brought into view.</summary>
    public event Action? RevealRequested;

    public IEnumerable<CanvasBox> Boxes
    {
        get
        {
            List<CanvasBox> boxes = new List<CanvasBox>();
            foreach (FlowNodeViewModel node in Nodes)
            {
                boxes.Add(new CanvasBox(node.X, node.Y, FlowNodeViewModel.Width, node.Height, node.IsSelected));
            }

            return boxes;
        }
    }

    public string Title { get; }

    /// <summary>The <c>type</c> of each kind of node the graph may hold.</summary>
    public IReadOnlyList<string> NodeChoices { get; }

    public ObservableCollection<FlowNodeViewModel> Nodes { get; } = new ObservableCollection<FlowNodeViewModel>();

    /// <summary>The part of the endless canvas the window shows.</summary>
    public FlowCanvasView View { get; } = new FlowCanvasView();

    public ObservableCollection<FlowLinkViewModel> Links { get; } = new ObservableCollection<FlowLinkViewModel>();

    [ObservableProperty]
    public partial FlowNodeViewModel? Selected { get; private set; }

    /// <summary>The selected node's values, one field each, as the file holds them.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FieldViewModel> SelectedFields { get; private set; } = Array.Empty<FieldViewModel>();

    /// <summary>Whether the key is one the canvas sets, kept out of a node's fields and description.</summary>
    public static bool IsCanvasProperty(string key)
    {
        return Array.IndexOf(CanvasProperties, key) >= 0;
    }

    /// <summary>
    /// The Add menu's choices at a point of the canvas: a node of each declared kind, the root's under Flow. With
    /// <paramref name="from"/>, the pin a wire was dragged from, only kinds with a pin to wire it to, and the new node is wired to it.
    /// </summary>
    public IReadOnlyList<MenuChoice> GetAddChoices(double x, double y, FlowPinViewModel? from = null)
    {
        List<MenuChoice> choices = new List<MenuChoice>();
        foreach (string type in NodeChoices)
        {
            if (from is not null && !HasPinFor(type, from))
            {
                continue;
            }

            string name = DisplayNames.FromIdentifier(type);
            string group = "Game";
            if (Array.IndexOf(RootKinds, type) >= 0)
            {
                group = "Flow";
            }

            AddChoice adding = new AddChoice(this, type, x, y, from);
            choices.Add(new MenuChoice(name, adding.Run, group, "Flow"));
        }

        return choices;
    }

    /// <summary>The pin whose dot is within <paramref name="radius"/> of the point, nearest first, so pins are easy to hit.</summary>
    public FlowPinViewModel? FindPin(double x, double y, double radius = PinRadius)
    {
        FlowPinViewModel? nearest = null;
        double best = radius * radius;
        foreach (FlowNodeViewModel node in Nodes)
        {
            FindNearest(node.Inputs, x, y, ref best, ref nearest);
            FindNearest(node.Outputs, x, y, ref best, ref nearest);
        }

        return nearest;
    }

    /// <summary>
    /// Where a wire dragged from <paramref name="from"/> lands when dropped at the point: anywhere over a node, or within
    /// <see cref="DropRadius"/> of it, picks that node's nearest pin that can take the wire; null on empty space.
    /// </summary>
    public FlowPinViewModel? FindDropTarget(double x, double y, FlowPinViewModel from)
    {
        FlowPinViewModel? nearest = null;
        double best = double.MaxValue;
        foreach (FlowNodeViewModel node in Nodes)
        {
            if (node == from.Node || !IsNear(node, x, y))
            {
                continue;
            }

            IReadOnlyList<FlowPinViewModel> pins = node.Outputs;
            if (from.IsOutput)
            {
                pins = node.Inputs;
            }

            FindNearest(pins, x, y, ref best, ref nearest);
        }

        return nearest;
    }

    /// <summary>Adds a node of the kind at the point, named by its kind and a free number.</summary>
    public FlowNodeViewModel AddNode(string type, double x, double y)
    {
        JsonObject node = new JsonObject();
        node["id"] = GetFreeId(type);
        node["type"] = type;
        node["x"] = Math.Round(x, 1);
        node["y"] = Math.Round(y, 1);
        AddStart(node, type);
        _nodes.Add(node);
        FlowNodeViewModel created = CreateNode(node);
        Nodes.Add(created);
        Select(created);
        _edited();
        return created;
    }

    /// <summary>Gives a new node the fields its kind starts with, so the inspector shows them to fill.</summary>
    private void AddStart(JsonObject node, string type)
    {
        string json;
        if (!_types.TryGetStart(type, out json))
        {
            return;
        }

        JsonObject? start = JsonNode.Parse(json) as JsonObject;
        if (start is null)
        {
            return;
        }

        List<string> keys = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> property in start)
        {
            keys.Add(property.Key);
        }

        foreach (string key in keys)
        {
            JsonNode? value = start[key];
            start.Remove(key);
            if (node[key] is null)
            {
                node[key] = value;
            }
        }
    }

    /// <summary>Removes the node and every wire to or from it.</summary>
    public void RemoveNode(FlowNodeViewModel node)
    {
        List<FlowLinkViewModel> touching = new List<FlowLinkViewModel>();
        foreach (FlowLinkViewModel link in Links)
        {
            if (link.Touches(node))
            {
                touching.Add(link);
            }
        }

        foreach (FlowLinkViewModel link in touching)
        {
            RemoveLink(link);
        }

        _nodes.Remove(node.Node);
        Nodes.Remove(node);
        if (Selected == node)
        {
            Select(null);
        }

        _edited();
    }

    /// <summary>Frames the selected node, or every node when none is selected, in a view of the given size (F).</summary>
    public void FrameSelected(double width, double height)
    {
        List<FlowNodeViewModel> framed = new List<FlowNodeViewModel>();
        if (Selected is not null)
        {
            framed.Add(Selected);
        }
        else
        {
            framed.AddRange(Nodes);
        }

        if (framed.Count == 0)
        {
            return;
        }

        double minX = double.MaxValue;
        double minY = double.MaxValue;
        double maxX = double.MinValue;
        double maxY = double.MinValue;
        foreach (FlowNodeViewModel node in framed)
        {
            minX = Math.Min(minX, node.X);
            minY = Math.Min(minY, node.Y);
            maxX = Math.Max(maxX, node.X + FlowNodeViewModel.Width);
            maxY = Math.Max(maxY, node.Y + node.Height);
        }

        View.Frame(minX, minY, maxX, maxY, width, height);
    }

    [RelayCommand]
    public void RemoveSelected()
    {
        if (Selected is not null)
        {
            RemoveNode(Selected);
        }
    }

    public void MoveNode(FlowNodeViewModel node, double x, double y)
    {
        node.MoveTo(x, y);
        foreach (FlowLinkViewModel link in Links)
        {
            if (link.Touches(node))
            {
                link.Refresh();
            }
        }

        _edited();
    }

    /// <summary>Wires an output pin to an input pin of another node, in either order; an output leads to one input, so its old wire goes.</summary>
    public bool Connect(FlowPinViewModel first, FlowPinViewModel second)
    {
        FlowPinViewModel output = first;
        FlowPinViewModel input = second;
        if (!first.IsOutput)
        {
            output = second;
            input = first;
        }

        if (!output.IsOutput || input.IsOutput || output.Node == input.Node)
        {
            return false;
        }

        List<FlowLinkViewModel> old = new List<FlowLinkViewModel>();
        foreach (FlowLinkViewModel link in Links)
        {
            if (link.Output == output)
            {
                old.Add(link);
            }
        }

        foreach (FlowLinkViewModel link in old)
        {
            RemoveLink(link);
        }

        JsonObject written = new JsonObject();
        written["from"] = output.Node.Id;
        written["to"] = input.Node.Id;
        if (output.Name != FlowNodeViewModel.OutputName)
        {
            written["output"] = output.Name;
        }

        _links.Add(written);
        Links.Add(new FlowLinkViewModel(written, output, input));
        _edited();
        return true;
    }

    /// <summary>Removes every wire to or from the pin.</summary>
    public void Disconnect(FlowPinViewModel pin)
    {
        List<FlowLinkViewModel> removed = new List<FlowLinkViewModel>();
        foreach (FlowLinkViewModel link in Links)
        {
            if (link.Output == pin || link.Input == pin)
            {
                removed.Add(link);
            }
        }

        foreach (FlowLinkViewModel link in removed)
        {
            RemoveLink(link);
        }

        if (removed.Count > 0)
        {
            _edited();
        }
    }

    /// <summary>Selects the node and asks for it to be framed.</summary>
    public void Reveal(FlowNodeViewModel node)
    {
        Select(node);
        RevealRequested?.Invoke();
    }

    public void Select(FlowNodeViewModel? node)
    {
        if (Selected is not null)
        {
            Selected.IsSelected = false;
        }

        Selected = node;
        if (node is null)
        {
            SelectedFields = Array.Empty<FieldViewModel>();
            return;
        }

        node.IsSelected = true;
        List<FieldViewModel> fields = new List<FieldViewModel>();
        List<string> keys = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> property in node.Node)
        {
            if (!IsCanvasProperty(property.Key))
            {
                keys.Add(property.Key);
            }
        }

        foreach (string key in keys)
        {
            NodeEdit edit = new NodeEdit(this, node);
            FlowNodeRoot root = new FlowNodeRoot(node.Node, edit.Run, _scene);
            string[] path = new string[] { key };
            JsonFieldValue value = new JsonFieldValue(root, key, path, null);
            fields.Add(FieldFactory.Create(value, _files));
        }

        SelectedFields = fields;
    }

    private static void FindNearest(IReadOnlyList<FlowPinViewModel> pins, double x, double y, ref double best, ref FlowPinViewModel? nearest)
    {
        foreach (FlowPinViewModel pin in pins)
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

    private static bool IsNear(FlowNodeViewModel node, double x, double y)
    {
        bool inX = x >= node.X - DropRadius && x <= node.X + FlowNodeViewModel.Width + DropRadius;
        bool inY = y >= node.Y - DropRadius && y <= node.Y + node.Height + DropRadius;
        return inX && inY;
    }

    private static JsonArray GetArray(JsonObject file, string key)
    {
        JsonArray? array = file[key] as JsonArray;
        if (array is null)
        {
            array = new JsonArray();
            file[key] = array;
        }

        return array;
    }

    private void AddWired(string type, double x, double y, FlowPinViewModel? from)
    {
        FlowNodeViewModel added = AddNode(type, x, y);
        if (from is null)
        {
            return;
        }

        IReadOnlyList<FlowPinViewModel> pins = added.Outputs;
        if (from.IsOutput)
        {
            pins = added.Inputs;
        }

        if (pins.Count > 0)
        {
            Connect(from, pins[0]);
        }
    }

    private bool HasPinFor(string type, FlowPinViewModel from)
    {
        FlowNodeLook look = FlowNodeLook.For(type);
        if (from.IsOutput)
        {
            return look.Kind != "Start";
        }

        return look.Kind != "Finish";
    }

    private void EditSelected(FlowNodeViewModel node)
    {
        node.Refresh();
        _edited();
    }

    private void RemoveLink(FlowLinkViewModel link)
    {
        _links.Remove(link.Link);
        Links.Remove(link);
    }

    private FlowNodeViewModel CreateNode(JsonObject node)
    {
        string type = string.Empty;
        JsonValue? written = node["type"] as JsonValue;
        string? text;
        if (written is not null && written.TryGetValue(out text) && text is not null)
        {
            type = text;
        }

        ReadOnlySpan<string> declared = _types.GetOutputs(type);
        string[] outputs = declared.ToArray();
        return new FlowNodeViewModel(node, type, outputs);
    }

    /// <summary>The wire of a link between pins that exist; a link to a missing node or pin isn't drawn but stays in the file.</summary>
    private FlowLinkViewModel? CreateLink(JsonObject link)
    {
        FlowNodeViewModel? from = FindNode(ReadText(link, "from"));
        FlowNodeViewModel? to = FindNode(ReadText(link, "to"));
        if (from is null || to is null || from.Outputs.Count == 0 || to.Inputs.Count == 0)
        {
            return null;
        }

        FlowPinViewModel? output = from.Outputs[0];
        JsonValue? named = link["output"] as JsonValue;
        if (named is not null)
        {
            string? name;
            int number;
            if (named.TryGetValue(out name) && name is not null)
            {
                output = from.FindPin(name, true);
            }
            else if (named.TryGetValue(out number))
            {
                output = null;
                if (number >= 0 && number < from.Outputs.Count)
                {
                    output = from.Outputs[number];
                }
            }
        }

        if (output is null)
        {
            return null;
        }

        return new FlowLinkViewModel(link, output, to.Inputs[0]);
    }

    private FlowNodeViewModel? FindNode(string id)
    {
        foreach (FlowNodeViewModel node in Nodes)
        {
            if (node.Id == id)
            {
                return node;
            }
        }

        return null;
    }

    private static string ReadText(JsonObject entry, string key)
    {
        JsonValue? value = entry[key] as JsonValue;
        string? text;
        if (value is not null && value.TryGetValue(out text) && text is not null)
        {
            return text;
        }

        return string.Empty;
    }

    private string GetFreeId(string type)
    {
        HashSet<string> taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (FlowNodeViewModel node in Nodes)
        {
            taken.Add(node.Id);
        }

        if (!taken.Contains(type))
        {
            return type;
        }

        int number = 2;
        while (taken.Contains(type + number.ToString(CultureInfo.InvariantCulture)))
        {
            number++;
        }

        return type + number.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Places the nodes a file gives no place, as one written by hand: in a row from the start, each a column further than the node
    /// that leads to it, so the graph reads left to right; moving one writes its place.
    /// </summary>
    private void LayOutUnplaced()
    {
        Dictionary<FlowNodeViewModel, int> columns = new Dictionary<FlowNodeViewModel, int>();
        Dictionary<int, int> rows = new Dictionary<int, int>();
        foreach (FlowNodeViewModel node in Nodes)
        {
            if (node.Node.ContainsKey("x"))
            {
                return;
            }
        }

        for (int index = 0; index < Nodes.Count; index++)
        {
            FlowNodeViewModel node = Nodes[index];
            int column = 0;
            foreach (FlowLinkViewModel link in Links)
            {
                int before;
                if (link.Input.Node == node && columns.TryGetValue(link.Output.Node, out before))
                {
                    column = Math.Max(column, before + 1);
                }
            }

            if (!columns.ContainsKey(node) && column == 0 && index > 0)
            {
                column = index;
            }

            columns[node] = column;
            int row;
            rows.TryGetValue(column, out row);
            rows[column] = row + 1;
            node.Place(column * (FlowNodeViewModel.Width + 60), row * 140);
        }
    }

    /// <summary>Tells the minimap when a node comes, goes, moves or is selected.</summary>
    private void WatchBoxes()
    {
        foreach (FlowNodeViewModel node in Nodes)
        {
            node.PropertyChanged += HandleNodeChanged;
        }

        Nodes.CollectionChanged += HandleNodesChanged;
    }

    private void HandleNodesChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        if (args.OldItems is not null)
        {
            foreach (object? item in args.OldItems)
            {
                FlowNodeViewModel? node = item as FlowNodeViewModel;
                if (node is not null)
                {
                    node.PropertyChanged -= HandleNodeChanged;
                }
            }
        }

        if (args.NewItems is not null)
        {
            foreach (object? item in args.NewItems)
            {
                FlowNodeViewModel? node = item as FlowNodeViewModel;
                if (node is not null)
                {
                    node.PropertyChanged += HandleNodeChanged;
                }
            }
        }

        BoxesChanged?.Invoke();
    }

    private void HandleNodeChanged(object? sender, PropertyChangedEventArgs e)
    {
        BoxesChanged?.Invoke();
    }

    /// <summary>An Add menu choice: adds a node of its kind at its point, wired to the pin dragged from.</summary>
    private sealed class AddChoice
    {
        private readonly FlowGraphViewModel _graph;
        private readonly string _type;
        private readonly double _x;
        private readonly double _y;
        private readonly FlowPinViewModel? _from;

        public AddChoice(FlowGraphViewModel graph, string type, double x, double y, FlowPinViewModel? from)
        {
            _graph = graph;
            _type = type;
            _x = x;
            _y = y;
            _from = from;
        }

        public void Run()
        {
            _graph.AddWired(_type, _x, _y, _from);
        }
    }

    /// <summary>What a field's edit of a node does: its description again, and the file held.</summary>
    private sealed class NodeEdit
    {
        private readonly FlowGraphViewModel _graph;
        private readonly FlowNodeViewModel _node;

        public NodeEdit(FlowGraphViewModel graph, FlowNodeViewModel node)
        {
            _graph = graph;
            _node = node;
        }

        public void Run()
        {
            _graph.EditSelected(_node);
        }
    }
}
