namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Sent as the music heard reaches a beat (the latest, when a frame passed more than one): the bar of the arrangement and the beat, counted from 1.</summary>
public readonly record struct MusicBeatEvent(string Arrangement, int Bar, int Beat);
