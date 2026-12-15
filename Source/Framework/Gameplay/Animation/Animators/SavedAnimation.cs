using System;
using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// A character's animation as a save keeps it: what plays in each scope with its time and phase, and its logic's machines and smoothed
/// parameters; a load plays them on where they were, without the cross-fades that were under way.
/// </summary>
public sealed class SavedAnimation
{
    public readonly Dictionary<string, SavedPlay> Scopes = new Dictionary<string, SavedPlay>(StringComparer.Ordinal);

    public LogicSnapshot? Logic;
}
