using FlickerVoid.Engine.Animation.Logic;
using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>
/// A character's animation as a save keeps it: what plays in each scope with its time and phase, its logic's machines and smoothed
/// parameters, and the timeline it played; a load plays them on where they were, without the cross-fades that were under way.
/// </summary>
public sealed class SavedAnimation
{
    public Dictionary<string, SavedPlay> Scopes { get; set; } = [];

    public LogicSnapshot? Logic { get; set; }

    /// <summary>The timeline the character played, when it played one.</summary>
    public SavedTimeline? Timeline { get; set; }
}
