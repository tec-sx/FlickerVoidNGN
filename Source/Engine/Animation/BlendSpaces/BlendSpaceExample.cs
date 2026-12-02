namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>A clip placed in a blend space: its content path and its place on each axis, a missing or null value measured from the clip.</summary>
public sealed class BlendSpaceExample
{
    public string Clip { get; set; } = "";

    public List<float?> Position { get; set; } = [];
}
