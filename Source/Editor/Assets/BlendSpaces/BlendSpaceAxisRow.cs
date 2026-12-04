using FlickerVoid.Engine.Animation.BlendSpaces;

namespace FlickerVoid.Editor.Assets.BlendSpaces;

/// <summary>A blend space's axis as the Blend space tab lists it: its parameter, what it measures and where its examples reach.</summary>
public sealed record BlendSpaceAxisRow(string Name, BlendSpaceMeasure Measure, float Minimum, float Maximum)
{
    /// <summary>The unit of the axis's values: "m/s" for speed, "°" for direction, "°/s" for turn, none otherwise.</summary>
    public string Unit => Measure switch
    {
        BlendSpaceMeasure.Speed => "m/s",
        BlendSpaceMeasure.Direction => "°",
        BlendSpaceMeasure.Turn => "°/s",
        _ => "",
    };
}
