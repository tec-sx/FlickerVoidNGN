namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A timeline's lane, checked: the binding it plays on by index, its clips and events in order, and for each clip the binding of its
/// item (an attachment's) and of its place (a warp's, look's or reach's), -1 where it has none.
/// </summary>
public sealed record TimelineTrack(TimelineLane Lane, int Binding, TimelineClip[] Clips, int[] Items, int[] Places, TimelineEvent[] Events);
