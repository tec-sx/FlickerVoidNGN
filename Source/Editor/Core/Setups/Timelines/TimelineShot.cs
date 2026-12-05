using System.Numerics;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>
/// What the Timelines view's preview draws at one time of the timeline: the bound characters, the other bound entities as boxes,
/// the places its clips name and the lines to them, and the point and radius the view frames, which stay as the timeline plays.
/// </summary>
public sealed record TimelineShot(
    IReadOnlyList<ShotFigure> Figures,
    IReadOnlyList<ShotBox> Boxes,
    IReadOnlyList<ShotMark> Marks,
    IReadOnlyList<ShotLine> Lines,
    Vector3 Focus,
    float Radius);
