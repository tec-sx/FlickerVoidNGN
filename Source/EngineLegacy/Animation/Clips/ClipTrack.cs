namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>An animated track of a compressed clip: the clip joint it moves and which part of it.</summary>
public readonly record struct ClipTrack(int Joint, TrackPart Part);
