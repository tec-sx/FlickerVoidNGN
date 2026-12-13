namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>The line of its grid a cue is left on when another is asked for, counted from the cue's start.</summary>
public enum MusicCueLeave
{
    Bar,

    Phrase,

    /// <summary>The end of the pass under way, however long the cue is.</summary>
    End,
}
