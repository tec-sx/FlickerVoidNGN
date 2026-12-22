using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>
/// A named point on an arrangement's bars that the music tells each time it passes it, so gameplay can act on the beat of a song;
/// in a cue it is told once a pass. One that names a layer is told only while that layer sounds.
/// </summary>
public sealed class MusicMarker
{
    public Tag Name;

    /// <summary>Counted from 1, with fractions: 2.5 is the third beat of a four-beat bar's second bar.</summary>
    public double Bar;

    /// <summary>The layer's name; empty for a point of the whole arrangement.</summary>
    public string Layer;

    public MusicMarker(Tag name, double bar, string layer)
    {
        Name = name;
        Bar = bar;
        Layer = layer;
    }
}
