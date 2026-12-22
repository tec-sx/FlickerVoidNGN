namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>What the music did.</summary>
public enum MusicEventType : byte
{
    /// <summary>A change to the cue named waits for its line.</summary>
    CueQueued,

    /// <summary>The cue named began to be heard.</summary>
    CueStarted,

    /// <summary>The music heard passed the marker named, on its bar.</summary>
    Marker,

    /// <summary>A beat of the music bus began: its bar and beat.</summary>
    Beat,

    /// <summary>The shot named waits for its block: how many bars until it sounds, and how long it lasts.</summary>
    ShotQueued,
    ShotStarted,
    ShotEnded,

    /// <summary>A cue change or a stop dropped the shot's block before it sounded.</summary>
    ShotDropped,
}
