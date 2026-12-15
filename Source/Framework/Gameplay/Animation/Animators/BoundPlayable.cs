using Straylight.Framework.Gameplay.Animation.Playables;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>A clip or blend space bound to a setup's body, ready to play in a scope, and whether it scales a joint.</summary>
internal sealed class BoundPlayable
{
    public readonly Playable Playable;

    public readonly bool ScalesJoints;

    public BoundPlayable(Playable playable, bool scalesJoints)
    {
        Playable = playable;
        ScalesJoints = scalesJoints;
    }
}
