using System.Numerics;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>A colour of the cue palette: its name, the theme's key and its value as a cue's file keeps it.</summary>
public sealed record CueColor(string Name, string ThemeKey, Vector3 Value);
