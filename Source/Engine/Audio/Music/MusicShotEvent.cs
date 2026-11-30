namespace FlickerVoid.Engine.Audio.Music;

/// <summary>
/// Sent when a shot is queued for its line, when it starts sounding and when it ends; <paramref name="Wait"/> is the bars from what is
/// heard to its line when it is queued, and <paramref name="Length"/> the bars its sound lasts (both 0 without a tempo).
/// </summary>
public readonly record struct MusicShotEvent(string Arrangement, string Shot, MusicShotEventKind Kind, double Wait = 0, double Length = 0);
