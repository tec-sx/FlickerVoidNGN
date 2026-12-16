using Straylight.Editor.Core.Setups.Files;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Setups.Live;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

namespace Straylight.Editor.Core.Setups.Graphs;

/// <summary>
/// A node on the Pose graph view (board 11): its title and category, its input pins down the left and its output on the first row's
/// right, and a line under them telling what it does, what it costs or where it runs; lit while it ran live, dimmed when it did not.
/// </summary>
public sealed partial class SetupGraphNode : ObservableObject
{
    public const double Width = 196;

    public const double HeaderHeight = 26;

    public const double RowHeight = 20;

    /// <summary>The line under the pins, with a little room below it.</summary>
    public const double SummaryHeight = 24;

    /// <summary>How far inside the node's edge its pins' dots stand.</summary>
    public const double PinInset = 12;

    private const string WeightPin = "Weight";

    private IReadOnlyList<GraphPin> _pins = [];

    public SetupGraphNode(GraphNode node, string type)
    {
        Node = node;
        Type = type;
        Look = SetupNodeLook.Find(type);
        if (node is not OutputNode)
        {
            string name = node.Output == PinKind.Pose ? "Pose" : "Value";
            Output = new SetupGraphPin(this, name, node.Output, true, 0);
        }
    }

    public GraphNode Node { get; }

    /// <summary>Its <c>$type</c>.</summary>
    public string Type { get; }

    public string Id => Node.Id;

    public SetupNodeLook Look { get; }

    public SetupNodeCategory Category => Look.Category;

    public string Kind => Look.Kind;

    public string Icon => Look.Icon;

    /// <summary>The parameter or scope it reads, else its type's title.</summary>
    public string Title => Node switch
    {
        ParameterNode { Name.Length: > 0 } parameter => parameter.Name,
        ScopeNode { Scope.Length: > 0 } scope => scope.Scope,
        _ => Look.Title,
    };

    /// <summary>A faint word after the title: "scope" on a scope's node.</summary>
    public string Note => Node is ScopeNode ? "scope" : "";

    /// <summary>The node's input pins as its type gives them, shown or not.</summary>
    public IReadOnlyList<GraphPin> AllPins => _pins;

    /// <summary>The input pins drawn, in order: all but the unwired weight of a node that changes a pose, which its form sets.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Rows), nameof(Height))]
    public partial IReadOnlyList<SetupGraphPin> Inputs { get; private set; } = [];

    public SetupGraphPin? Output { get; }

    public int Rows => Math.Max(Inputs.Count, 1);

    public double Height => HeaderHeight + (Rows * RowHeight) + SummaryHeight;

    public double X => Node.X;

    public double Y => Node.Y;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Whether it ran and changed its pose on the frame shown live.</summary>
    [ObservableProperty]
    public partial bool IsLive { get; private set; }

    /// <summary>Whether it did not run on the frame shown live, or ran and passed its pose on as it came.</summary>
    [ObservableProperty]
    public partial bool IsIdle { get; private set; }

    /// <summary>Whether its pose is pinned on its wire.</summary>
    [ObservableProperty]
    public partial bool IsWatched { get; internal set; }

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>What the check finds wrong with it, such as a limb the character has not; empty for nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string Problem { get; set; } = "";

    public bool HasProblem => Problem.Length > 0;

    /// <summary>Whether what the pointer is over beside the graph, such as a limb on the Character tab, lights this node.</summary>
    [ObservableProperty]
    public partial bool IsLit { get; set; }

    /// <summary>Its share of the graph's cost on the frame shown live, 0 to 1, for the Cost mode's bar.</summary>
    [ObservableProperty]
    public partial double CostShare { get; private set; }

    /// <summary>Its report on the frame shown live; null while not live.</summary>
    public LiveNode? Report { get; private set; }

    public SetupGraphPin? FindInput(string name) => Inputs.FirstOrDefault(pin => pin.Name == name);

    /// <summary>Lays out its input pins, noting the wired ones and leaving out an unwired weight of a node that changes a pose.</summary>
    internal void SetPins(IReadOnlyList<GraphPin> pins, IReadOnlySet<string> linked)
    {
        _pins = pins;
        List<SetupGraphPin> shown = [];
        foreach (GraphPin pin in pins)
        {
            bool isLinked = linked.Contains(pin.Name);
            if (!isLinked && Node is ProceduralNode && pin.Name == WeightPin)
            {
                continue;
            }

            SetupGraphPin input = new(this, pin.Name, pin.Kind, false, shown.Count) { IsLinked = isLinked };
            shown.Add(input);
        }

        Inputs = shown;
    }

    /// <summary>
    /// Shows the frame's report in the mode: what it does now (or, while not live, what it is set to), what it cost against the graph's
    /// <paramref name="total"/> seconds, or the levels of detail it runs at. <paramref name="machine"/> tells what plays into a scope.
    /// </summary>
    internal void Show(SetupGraphMode mode, LiveNode? report, bool live, double total, string machine)
    {
        Report = live ? report : null;
        bool ran = live && report is { Ran: true };
        bool idle = live && (!ran || report!.Idle);
        IsLive = ran && !idle;
        IsIdle = idle;
        CostShare = ran && total > 0 && Node is not OutputNode ? Math.Min(report!.Seconds / total, 1) : 0;
        Summary = mode switch
        {
            SetupGraphMode.Cost => DescribeCost(live, ran),
            SetupGraphMode.Lod => DescribeLods(),
            _ => DescribeFlow(live, idle, machine),
        };
    }

    internal void MoveTo(double x, double y)
    {
        Node.X = (float)x;
        Node.Y = (float)y;
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }

    internal void Retitle() => OnPropertyChanged(nameof(Title));

    private static string Milliseconds(double seconds) => $"{(seconds * 1000).ToString("0.000", CultureInfo.InvariantCulture)} ms";

    private string DescribeFlow(bool live, bool idle, string machine)
    {
        if (idle)
        {
            return "idle";
        }

        string said = live ? DescribeLive(machine) : DescribeSettings();
        if (Node is not ProceduralNode { FarthestLod: < PoseGraph.LodCount - 1 } procedural)
        {
            return said;
        }

        string lod = $"to LOD {procedural.FarthestLod}";
        return said.Length == 0 ? lod : $"{said} · {lod}";
    }

    private string DescribeLive(string machine)
    {
        if (Node is OutputNode)
        {
            return $"{Report!.Writes} joints · {Milliseconds(Report.Seconds)}";
        }

        if (Node is ScopeNode && machine.Length > 0)
        {
            return machine;
        }

        return Report!.Summary;
    }

    /// <summary>What the node is set to play or read, for the canvas while not live.</summary>
    private string DescribeSettings()
    {
        return Node switch
        {
            ClipNode clip => Path.GetFileNameWithoutExtension(clip.Clip),
            BlendSpaceNode space => Path.GetFileNameWithoutExtension(space.BlendSpace),
            BlendByMaskNode mask => mask.Mask,
            SwitchByTagNode tag => SetupTags.Name(tag.Tag),
            _ => "",
        };
    }

    private string DescribeCost(bool live, bool ran)
    {
        if (!live)
        {
            return "";
        }

        if (!ran)
        {
            return "idle";
        }

        if (Report!.Seconds <= 0)
        {
            return "";
        }

        string cost = Milliseconds(Report.Seconds);
        return Report.Writes > 0 ? $"{cost} · {Report.Writes} joints" : cost;
    }

    private string DescribeLods()
    {
        if (Node is not ProceduralNode { FarthestLod: < PoseGraph.LodCount - 1 } procedural)
        {
            return "every LOD";
        }

        return procedural.FarthestLod == 0 ? "LOD 0" : $"LOD 0 to {procedural.FarthestLod}";
    }
}
