namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

/// <summary>
/// A clip placed in a blend space: its content path, its place on each axis (a missing or null value measured from the clip),
/// and the rate it plays at, which its measured speed and turn follow.
/// </summary>
public sealed class BlendSpaceExample
{
    public string Clip { get; set; } = "";

    public List<float?> Position { get; set; } = [];

    public float Rate { get; set; } = 1;
}
