namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// The names game code gives a character's procedural nodes places by: a limb's name for its IK (<c>Arm.Right</c>), <see cref="Look"/>
/// for whom it looks at, a warp's target (<c>Handle</c>). A name with no place leaves its node to the animation.
/// </summary>
public static class AnimationTargets
{
    /// <summary>The name the look node reads when it names no other.</summary>
    public const string Look = "Look";
}
