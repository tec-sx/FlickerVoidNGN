using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A block of a timeline file that an extension reads, as <c>"seat": { ... }</c>: registered by its name with
/// <see cref="AnimationTypes.RegisterTimelineBlock"/>, read with the file, checked once the timeline is, and found by its name
/// on the file or the timeline by the extension's own code.
/// </summary>
public abstract class TimelineBlock : IAnimationData
{
    public abstract void Read(JsonElement data, AnimationReader reader);

    /// <summary>
    /// Adds to <paramref name="problems"/> what keeps the block from working in its timeline, which is checked already; throws
    /// <see cref="System.IO.InvalidDataException"/> for what makes no sense, as a binding the timeline doesn't name.
    /// </summary>
    public virtual void Check(Timeline timeline, List<TimelineProblem> problems)
    {
    }
}
