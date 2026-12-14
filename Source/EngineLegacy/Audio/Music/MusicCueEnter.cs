namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Where a cue is entered when the music changes to it.</summary>
public enum MusicCueEnter
{
    /// <summary>At its first bar.</summary>
    Start,

    /// <summary>As far into it as the music was into the cue it left, wrapped by its length.</summary>
    SamePosition,
}
