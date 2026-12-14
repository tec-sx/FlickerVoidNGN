namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Who waits for a timeline asked for and what to call once it ends, or once it is refused without playing.</summary>
public sealed record TimelineWait(object Owner, Action Done);
