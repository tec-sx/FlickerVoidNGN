using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// One dimension of a blend space: its name, which is the parameter and the graph pin that set it, what it measures, and how far
/// it reaches; the examples widen a range that does not hold them.
/// </summary>
public sealed class BlendSpaceAxis : IAnimationData
{
    public string Name = "";

    public BlendSpaceMeasure Measure;

    public float? Minimum;

    public float? Maximum;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Name = reader.ReadString(data, "name", Name);
        Measure = reader.ReadEnum(data, "measure", Measure);
        Minimum = reader.ReadOptionalFloat(data, "minimum", Minimum);
        Maximum = reader.ReadOptionalFloat(data, "maximum", Maximum);
    }
}
