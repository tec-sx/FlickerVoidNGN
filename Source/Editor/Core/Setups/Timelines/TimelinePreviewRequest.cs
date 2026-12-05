using FlickerVoid.Engine.Animation.Graphs;
using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// What the Timelines view asks its preview for: the setup file as edited under its path, which <paramref name="Revision"/> counts the
/// edits of, the timeline, the level's entity each binding is shown with by name, the time, the selected clip and whether to show ghosts.
/// </summary>
public sealed record TimelinePreviewRequest(
    string Setup,
    PoseGraphFile File,
    int Revision,
    string Timeline,
    IReadOnlyDictionary<string, string> Entities,
    float Time,
    TimelineClip? Chosen,
    bool Ghosts);
