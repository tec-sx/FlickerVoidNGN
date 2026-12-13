namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>An arrangement on a bus's stack: whether one above it holds it, the bar it is at (where it stopped, when held; counted from 1) and the layers sounding.</summary>
public readonly record struct MusicStackEntry(string Arrangement, bool IsHeld, double Bar, int Layers);
