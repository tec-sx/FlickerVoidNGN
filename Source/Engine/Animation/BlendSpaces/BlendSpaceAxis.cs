namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>One dimension of a blend space: its name, which is the parameter and the graph pin that set it, and what it measures.</summary>
public sealed class BlendSpaceAxis
{
    public string Name { get; set; } = "";

    public BlendSpaceMeasure Measure { get; set; }
}
