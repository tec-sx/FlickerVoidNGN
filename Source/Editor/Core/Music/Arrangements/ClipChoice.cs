namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>A sound a clip can swap to: its file, its name, its waveform's peaks, its length against the clip's and whether the clip plays it.</summary>
public sealed record ClipChoice(string Path, string Name, float[]? Peaks, string LengthText, bool IsCurrent);
