namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>A scope a timeline plays into in place of the character's machine or animator: the timeline's play, null until a restored one claims it, and what it plays.</summary>
internal readonly record struct HeldScope(object? Owner, string Path);
