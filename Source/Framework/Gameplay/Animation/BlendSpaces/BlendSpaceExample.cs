using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// A clip placed in a blend space: its content path, its place on each axis (a missing or null value measured from the clip),
/// and the rate it plays at, which its measured speed and turn follow.
/// </summary>
public sealed class BlendSpaceExample : IAnimationData
{
    public string Clip = "";

    public List<float?> Position = new List<float?>();

    public float Rate = 1;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Clip = reader.ReadString(data, "clip", Clip);
        Position = reader.ReadOptionalFloatList(data, "position", Position);
        Rate = reader.ReadFloat(data, "rate", Rate);
    }
}
