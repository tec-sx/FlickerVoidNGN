using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// A sound a layer plays once at an edge of a cue: a fill-in ending as the cue starts (over the bars before it), when the layer
/// was not sounding; a fill-out starting as the cue is left, when the layer does not sound in what comes next.
/// </summary>
public sealed class MusicFill
{
    /// <summary>The name of the cue whose edge it plays at.</summary>
    public string Cue { get; set; } = string.Empty;

    public MusicFillKind Kind { get; set; }

    [ContentFile(".wav", ".ogg", ".fvsound")]
    public string Sound { get; set; } = string.Empty;
}
