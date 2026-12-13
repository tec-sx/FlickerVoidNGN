namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// Sent when a shot's block is queued, when it starts sounding, when it ends and when it is dropped; <paramref name="Wait"/> is the
/// bars from what is heard to the block when it is queued, <paramref name="Length"/> the bars its sound lasts (both 0 without a
/// tempo) and <paramref name="Block"/> the index of the block in the shot's blocks.
/// </summary>
public readonly record struct MusicShotEvent(string Arrangement, string Shot, MusicShotEventKind Kind, double Wait = 0, double Length = 0, int Block = -1);
