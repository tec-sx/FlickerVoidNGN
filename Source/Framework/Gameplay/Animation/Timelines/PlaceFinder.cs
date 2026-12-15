using Straylight.Framework.Gameplay.Animation.Animators;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// Finds places on things for timelines, as an extension adds them: the timeline player asks its finders, newest first, before it
/// looks for a place itself, and the first that finds the place gives it. A name a finder knows is never one to fall back from.
/// </summary>
public abstract class PlaceFinder
{
    /// <summary>Whether it finds places of the name, so a clip naming it is not checked against the thing's joints and named places.</summary>
    public abstract bool Knows(string name);

    /// <summary>Where the asked place is in the world now; false leaves it to the next finder and then to the animation.</summary>
    public abstract bool TryFind(in PlaceAsk ask, out AnimationTarget place);
}
