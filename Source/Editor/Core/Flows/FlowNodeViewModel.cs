using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Flows;

/// <summary>A node on the graph canvas: its title, its description of its values, its place and its pins, laid out in rows.</summary>
public sealed partial class FlowNodeViewModel : ObservableObject
{
    public const double Width = 200;

    public const double HeaderHeight = 24;

    /// <summary>The room for the description between the header and the pins, in nodes that have one.</summary>
    public const double TextHeight = 52;

    public const double RowHeight = 22;

    /// <summary>The name of a node's one input, and of the one output of a node that names none.</summary>
    public const string InputName = "In";

    public const string OutputName = "Out";

    private const int DescriptionLength = 120;

    private double _placeX;
    private double _placeY;

    /// <param name="node">The node's object in the file, edited in place: its id, type, place (<c>x</c>, <c>y</c>) and values.</param>
    /// <param name="outputs">The names the kind gives its outputs; a kind that names none has one, <see cref="OutputName"/>.</param>
    public FlowNodeViewModel(JsonObject node, string type, IReadOnlyList<string> outputs)
    {
        Node = node;
        Type = type;
        Title = DisplayNames.FromIdentifier(type);
        FlowNodeLook look = FlowNodeLook.For(type);
        Kind = look.Kind;
        Icon = look.Icon;
        List<FlowPinViewModel> inputs = new List<FlowPinViewModel>();
        if (Kind != "Start")
        {
            inputs.Add(new FlowPinViewModel(this, InputName, 0, false));
        }

        List<FlowPinViewModel> pins = new List<FlowPinViewModel>();
        if (Kind != "Finish")
        {
            if (outputs.Count == 0)
            {
                pins.Add(new FlowPinViewModel(this, OutputName, 0, true));
            }

            for (int index = 0; index < outputs.Count; index++)
            {
                pins.Add(new FlowPinViewModel(this, outputs[index], index, true));
            }
        }

        Inputs = inputs;
        Outputs = pins;
        Description = Describe(node);
    }

    public JsonObject Node { get; }

    /// <summary>The kind's name as the file gives it in <c>type</c>.</summary>
    public string Type { get; }

    public string Title { get; }

    /// <summary>What the node does, as <see cref="FlowNodeLook"/> groups it; tints the header.</summary>
    public string Kind { get; }

    public string Icon { get; }

    /// <summary>The height of the description's room: none for the start and finish, which have nothing to say.</summary>
    public double BodyHeight
    {
        get
        {
            if (Kind == "Start" || Kind == "Finish")
            {
                return 0;
            }

            return TextHeight;
        }
    }

    public string Id
    {
        get { return ReadText(Node, "id"); }
    }

    public double X
    {
        get
        {
            if (!Node.ContainsKey("x"))
            {
                return _placeX;
            }

            return ReadNumber(Node, "x");
        }
    }

    public double Y
    {
        get
        {
            if (!Node.ContainsKey("y"))
            {
                return _placeY;
            }

            return ReadNumber(Node, "y");
        }
    }

    public double Height
    {
        get { return HeaderHeight + BodyHeight + (Math.Max(Inputs.Count, Outputs.Count) * RowHeight) + 6; }
    }

    public IReadOnlyList<FlowPinViewModel> Inputs { get; }

    public IReadOnlyList<FlowPinViewModel> Outputs { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DescriptionLead), nameof(DescriptionText), nameof(DescriptionLines))]
    public partial string Description { get; private set; }

    /// <summary>A dialogue line's speaker, shown in bold over its text; empty for other nodes.</summary>
    public string DescriptionLead
    {
        get
        {
            string lead;
            string text;
            SplitDescription(Kind, Description, out lead, out text);
            return lead;
        }
    }

    /// <summary>How many lines of text fit under the speaker, if there is one.</summary>
    public int DescriptionLines
    {
        get
        {
            if (DescriptionLead.Length > 0)
            {
                return 2;
            }

            return 3;
        }
    }

    public string DescriptionText
    {
        get
        {
            string lead;
            string text;
            SplitDescription(Kind, Description, out lead, out text);
            return text;
        }
    }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Splits "Speaker: text" for a dialogue node; any other node's description is all text.</summary>
    public static void SplitDescription(string kind, string description, out string lead, out string text)
    {
        int colon = description.IndexOf(": ", StringComparison.Ordinal);
        if (kind != "Dialogue" || colon < 0)
        {
            lead = string.Empty;
            text = description;
            return;
        }

        lead = description.Substring(0, colon);
        text = description.Substring(colon + 2);
    }

    /// <summary>The node's values as the file holds them, its id, type and place left out: "Seconds 4", "Effects 3".</summary>
    public static string Describe(JsonObject node)
    {
        StringBuilder text = new StringBuilder();
        foreach (KeyValuePair<string, JsonNode?> property in node)
        {
            if (FlowGraphViewModel.IsCanvasProperty(property.Key))
            {
                continue;
            }

            if (text.Length > 0)
            {
                text.Append(", ");
            }

            text.Append(DisplayNames.FromIdentifier(property.Key));
            text.Append(' ');
            text.Append(DescribeValue(property.Value));
            if (text.Length > DescriptionLength)
            {
                break;
            }
        }

        return text.ToString();
    }

    public FlowPinViewModel? FindPin(string name, bool output)
    {
        IReadOnlyList<FlowPinViewModel> pins = Inputs;
        if (output)
        {
            pins = Outputs;
        }

        foreach (FlowPinViewModel pin in pins)
        {
            if (pin.Name == name)
            {
                return pin;
            }
        }

        return null;
    }

    internal void MoveTo(double x, double y)
    {
        Node["x"] = Math.Round(x, 1);
        Node["y"] = Math.Round(y, 1);
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }

    /// <summary>Places a node the file gave no place, writing nothing until it is moved.</summary>
    internal void Place(double x, double y)
    {
        _placeX = x;
        _placeY = y;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }

    internal void Refresh()
    {
        Description = Describe(Node);
    }

    private static string DescribeValue(JsonNode? value)
    {
        JsonArray? array = value as JsonArray;
        if (array is not null)
        {
            return array.Count.ToString(CultureInfo.InvariantCulture);
        }

        JsonObject? child = value as JsonObject;
        if (child is not null)
        {
            JsonNode? type = child["type"];
            if (type is not null)
            {
                return type.ToString();
            }

            return "…";
        }

        if (value is null)
        {
            return "none";
        }

        return value.ToString();
    }

    private static string ReadText(JsonObject node, string key)
    {
        JsonValue? value = node[key] as JsonValue;
        string? text;
        if (value is not null && value.TryGetValue(out text) && text is not null)
        {
            return text;
        }

        return string.Empty;
    }

    private static double ReadNumber(JsonObject node, string key)
    {
        JsonValue? value = node[key] as JsonValue;
        double number;
        if (value is not null && value.TryGetValue(out number))
        {
            return number;
        }

        return 0;
    }
}
