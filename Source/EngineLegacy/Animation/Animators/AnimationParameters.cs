using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// A character's blackboard, which game code writes and its animation reads: values by name, read by the setup's parameter nodes and
/// by blend spaces' axes, and tags, read by its tag switches.
/// </summary>
public struct AnimationParameters
{
    public AnimationParameters()
    {
    }

    public Dictionary<string, float> Values { get; set; } = [];

    /// <summary>The tags the character holds, such as <c>Status.Drunk</c>.</summary>
    public List<Tag> Tags { get; set; } = [];
}
