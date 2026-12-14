using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>A block of a shot layer as an item on its lane.</summary>
public sealed record ShotBlock(MusicShot Shot, MusicShotBlock Block);
