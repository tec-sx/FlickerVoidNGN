namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>One run of a pose node in its graph's order: the node, and for a node run once per input the input, else -1.</summary>
internal readonly struct GraphStep
{
    public readonly int Node;

    public readonly int Part;

    public GraphStep(int node, int part)
    {
        Node = node;
        Part = part;
    }
}
