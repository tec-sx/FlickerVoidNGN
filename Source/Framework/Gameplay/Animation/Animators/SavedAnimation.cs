using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// A character's animation as a save keeps it: what plays in each scope with its time and phase, its logic's machines and smoothed
/// parameters, and the timeline it played; a load plays them on where they were, without the cross-fades that were under way.
/// </summary>
public sealed class SavedAnimation
{
    public readonly Dictionary<string, SavedPlay> Scopes = new Dictionary<string, SavedPlay>(StringComparer.Ordinal);

    public LogicSnapshot? Logic;

    /// <summary>The timeline the character played, when it played one.</summary>
    public SavedTimeline? Timeline;
}
