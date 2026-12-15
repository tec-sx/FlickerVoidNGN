namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>What a procedural node compiled: the weights of its mask, null for every joint, and what its own kind compiled.</summary>
internal sealed class ProceduralData
{
    public readonly float[]? Mask;

    public readonly object? Inner;

    public ProceduralData(float[]? mask, object? inner)
    {
        Mask = mask;
        Inner = inner;
    }
}
