namespace Straylight.Framework.Flow;

/// <summary>A node's output joined to a node, by their places in the graph.</summary>
public readonly struct FlowLink
{
    public readonly int From;
    public readonly int Output;
    public readonly int To;

    public FlowLink(int from, int output, int to)
    {
        From = from;
        Output = output;
        To = to;
    }
}
