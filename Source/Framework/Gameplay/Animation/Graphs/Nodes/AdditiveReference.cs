namespace Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

/// <summary>What an additive node takes its Add pose as a difference from.</summary>
public enum AdditiveReference
{
    /// <summary>The body's rest pose: Add is a whole pose, such as a breathing clip, whose difference from rest is added.</summary>
    Rest,

    /// <summary>Nothing: Add is already a difference.</summary>
    None,
}
