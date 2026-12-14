namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>A wire from a node's output to an input pin of another node of a pose graph, by node id and pin name.</summary>
public sealed class GraphLink
{
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    public string Input { get; set; } = "";
}
