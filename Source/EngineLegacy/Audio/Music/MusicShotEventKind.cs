namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>What happened to a shot.</summary>
public enum MusicShotEventKind
{
    Queued,

    Started,

    Ended,

    /// <summary>A queued block was dropped before it played, by a cue change or a stop.</summary>
    Dropped,
}
