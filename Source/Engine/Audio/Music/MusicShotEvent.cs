namespace FlickerVoid.Engine.Audio.Music;

/// <summary>Sent when a shot is queued for its line, when it starts sounding and when it ends.</summary>
public readonly record struct MusicShotEvent(string Arrangement, string Shot, MusicShotEventKind Kind);
