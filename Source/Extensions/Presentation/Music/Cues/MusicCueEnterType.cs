namespace Straylight.Extensions.Presentation.Music.Cues;

/// <summary>Where a cue is entered when the music changes to it.</summary>
public enum MusicCueEnterType : byte
{
    /// <summary>At its first bar.</summary>
    Start,

    /// <summary>As far into it as the music was into the cue it left, wrapped by its length.</summary>
    SamePosition,
}
