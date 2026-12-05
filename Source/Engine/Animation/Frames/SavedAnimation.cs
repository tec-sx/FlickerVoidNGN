using FlickerVoid.Engine.Animation.Logic;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>
/// A character's animation as a save keeps it: what plays in each scope with its time and phase, and its logic's machines and
/// smoothed parameters; a load plays them on where they were, without the cross-fades that were under way.
/// </summary>
public sealed class SavedAnimation
{
    public Dictionary<string, SavedPlay> Scopes { get; set; } = [];

    public LogicSnapshot? Logic { get; set; }
}
