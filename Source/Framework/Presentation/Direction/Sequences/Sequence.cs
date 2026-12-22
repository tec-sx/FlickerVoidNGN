using System;

namespace Straylight.Framework.Presentation.Direction.Sequences;

/// <summary>
/// Things arranged in time, as a cutscene is, read from a <c>.slsequence</c> file: tracks, each aimed at a named value of some
/// entity, each with a curve of time and a curve of values. Read once and shared by every play of it. Pattern: Flyweight.
/// </summary>
public sealed class Sequence
{
    public const string Extension = ".slsequence";

    /// <summary>The longest a sequence plays, a day.</summary>
    public const float MostSeconds = 86400;

    public readonly string Path;
    public readonly float Duration;
    public readonly bool IsSkippable;

    private readonly SequenceTrack[] _tracks;

    public Sequence(string path, float duration, bool skippable, SequenceTrack[] tracks)
    {
        Path = path;
        Duration = duration;
        IsSkippable = skippable;
        _tracks = tracks;
    }

    public ReadOnlySpan<SequenceTrack> Tracks
    {
        get
        {
            return _tracks;
        }
    }
}
