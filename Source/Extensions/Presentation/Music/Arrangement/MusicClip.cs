namespace Straylight.Extensions.Presentation.Music.Arrangement;

/// <summary>A sound of a layer on the bars: from a bar (counted from 1) for a number of bars, its file starting over each time it ends.</summary>
public sealed class MusicClip
{
    /// <summary>A <c>.wav</c> or <c>.ogg</c> file, or a <c>.slsound</c> whose first clip it plays.</summary>
    public string Sound;
    public double Bar;
    public double Bars;

    public MusicClip(string sound, double bar, double bars)
    {
        Sound = sound;
        Bar = bar;
        Bars = bars;
    }
}
