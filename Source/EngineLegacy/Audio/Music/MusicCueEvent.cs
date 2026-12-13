namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Sent when a cue of the arrangement heard is queued (asked for, waiting for its line) and when it starts.</summary>
public readonly record struct MusicCueEvent(string Arrangement, string Cue, MusicCueEventKind Kind);
