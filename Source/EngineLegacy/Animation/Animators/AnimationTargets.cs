namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// The places game code gives a character's procedural nodes, by name: a limb's name for its IK (<c>Arm.Right</c>), <c>Look</c>
/// for whom it looks at, a warp's target (<c>Handle</c>). A name with no place leaves its node to the animation.
/// </summary>
public struct AnimationTargets
{
    /// <summary>The name the look node reads when it names no other.</summary>
    public const string Look = "Look";

    public AnimationTargets()
    {
    }

    public Dictionary<string, AnimationTarget> Targets { get; set; } = new(StringComparer.Ordinal);
}
