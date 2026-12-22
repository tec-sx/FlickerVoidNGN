using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// The sources setups' bindings fill parameters from, by name (<c>Mover.Speed</c>): each module or game adds those of its own
/// components, as no reflection reads them. A source is asked on the Engine's workers, for several actors at once, so it only reads. A game service.
/// </summary>
public sealed class AnimationBindings
{
    /// <summary>How fast the actor goes along the ground, in its own units a second, as the animation measures it.</summary>
    public const string MotionSpeed = "Motion.Speed";

    /// <summary>The degrees from straight ahead the actor goes, positive to its left, as the animation measures it.</summary>
    public const string MotionDirection = "Motion.Direction";

    /// <summary>How fast the actor turns, in degrees a second, positive to its left, as the animation measures it.</summary>
    public const string MotionTurnRate = "Motion.TurnRate";

    private readonly Dictionary<string, AnimationBindingSource> _sources = new Dictionary<string, AnimationBindingSource>(StringComparer.Ordinal);

    /// <summary>Adds the source under its name, replacing one of the same name.</summary>
    public void Add(string name, AnimationBindingSource source)
    {
        _sources[name] = source;
    }

    public bool TryGet(string name, out AnimationBindingSource source)
    {
        return _sources.TryGetValue(name, out source!);
    }
}
