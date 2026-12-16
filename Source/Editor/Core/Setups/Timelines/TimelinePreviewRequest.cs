using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>
/// What the Timelines view asks its preview for: the setup file as edited under its path, which <paramref name="Revision"/> counts the
/// edits of, the timeline, the level's entity each binding is shown with, the time, the selected clip and whether to show ghosts.
/// </summary>
public sealed record TimelinePreviewRequest(
    string Setup,
    PoseGraphFile File,
    int Revision,
    string Timeline,
    IReadOnlyDictionary<string, TimelineChoice> Entities,
    float Time,
    TimelineClip? Chosen,
    bool Ghosts)
{
    /// <summary>Whether the player comes to a two-sided target from the far side of its face, as from beyond a door.</summary>
    public bool OtherSide { get; init; }
}
