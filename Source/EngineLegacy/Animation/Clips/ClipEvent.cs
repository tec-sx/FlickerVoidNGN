namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>A named moment in a clip, such as a foot touching the ground, sent when playback passes it.</summary>
public readonly record struct ClipEvent(string Name, float Time);
