namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>Where music is on its grid: the bar and the beat in it, both counted from 1, and the bars from its start with fractions, from 0.</summary>
public readonly struct BarPosition
{
    public readonly int Bar;
    public readonly int Beat;
    public readonly double Bars;

    public BarPosition(int bar, int beat, double bars)
    {
        Bar = bar;
        Beat = beat;
        Bars = bars;
    }
}
