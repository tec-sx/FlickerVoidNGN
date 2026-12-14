namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>Which edge of its cue a fill plays at.</summary>
public enum MusicFillKind
{
    /// <summary>Ends as the cue starts.</summary>
    In,

    /// <summary>Starts as the cue is left.</summary>
    Out,
}
