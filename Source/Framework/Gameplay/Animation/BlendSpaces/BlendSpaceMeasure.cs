namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>What a blend space axis measures of an example's clip where the example gives no place on it.</summary>
public enum BlendSpaceMeasure
{
    /// <summary>Nothing: every example gives its place on the axis.</summary>
    None,

    /// <summary>Metres a second the clip moves the character: its root motion's, or the speed its file sets.</summary>
    Speed,

    /// <summary>Degrees from straight ahead the clip's root travels, positive to the left; the input wraps round at the back.</summary>
    Direction,

    /// <summary>Degrees a second the clip's root turns about the up axis, positive to the left.</summary>
    Turn,

    /// <summary>How far the clip's root climbs per metre it travels.</summary>
    Slope,
}
