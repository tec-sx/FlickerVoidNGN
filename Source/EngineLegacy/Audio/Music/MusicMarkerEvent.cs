namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Sent as the music heard passes a <see cref="MusicMarker"/>; <paramref name="Bar"/> is its bar counted from 1, and <paramref name="Layer"/> the layer it belongs to, empty for one of the whole arrangement.</summary>
public readonly record struct MusicMarkerEvent(string Arrangement, string Name, int Bar, string Layer = "");
