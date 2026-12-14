namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// A sound a clip can swap to: its file, its name, its waveform's peaks, its length against the clip's, whether the clip plays it
/// and whether it is longer than the clip, so cut.
/// </summary>
public sealed record ClipChoice(string Path, string Name, float[]? Peaks, string LengthText, bool IsCurrent)
{
    public bool IsCut { get; init; }

    /// <summary>How the sound fits the clip, to list them by: 0 whole, 1 repeated, 2 cut, 3 unread.</summary>
    public int Fit { get; init; }
}
