using System.ComponentModel.DataAnnotations;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// A named point on an arrangement's bars that sends a <see cref="MusicMarkerEvent"/> each time the music passes it, so gameplay can
/// act on the beat of a song: flash a light on the snare, open a door on the drop. In a cue it is sent once a pass.
/// </summary>
public sealed class MusicMarker
{
    public string Name { get; set; } = string.Empty;

    /// <summary>The bar it sits on, counted from 1, with fractions (2.5 is the third beat of a four-beat bar's second bar).</summary>
    [Range(1, 4096)]
    public double Bar { get; set; } = 1;

    /// <summary>The name of the layer it belongs to; it is sent only while that layer sounds; empty for a point of the whole arrangement.</summary>
    public string Layer { get; set; } = string.Empty;
}
