namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>How a blend space keeps its clips in step.</summary>
public enum BlendSpaceSync
{
    /// <summary>Every clip at the same share of its length.</summary>
    Time,

    /// <summary>Every clip at the same share of the way between its phase markers, so feet land together; time where a clip has none or a clip does not loop.</summary>
    Phase,

    /// <summary>Every clip on its own time at its rate.</summary>
    None,
}
