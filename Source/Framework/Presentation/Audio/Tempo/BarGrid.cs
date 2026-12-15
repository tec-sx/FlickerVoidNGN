using System;

namespace Straylight.Framework.Presentation.Audio.Tempo;

/// <summary>The lines of a grid of bars, counted in bars.</summary>
public static class BarGrid
{
    /// <summary>The bars between two lines of the quantize: a beat, a bar or a phrase; 0 for none.</summary>
    public static double GetUnit(int beatsPerBar, int phraseBars, QuantizeType quantize)
    {
        switch (quantize)
        {
            case QuantizeType.Beat:
                return 1.0 / beatsPerBar;
            case QuantizeType.Bar:
                return 1;
            case QuantizeType.Phrase:
                return phraseBars;
            default:
                return 0;
        }
    }

    /// <summary>The first line, a whole number of units from the start, on or after a position; the position itself without a unit.</summary>
    public static double NextLine(double position, double unit)
    {
        if (unit <= 0)
        {
            return position;
        }

        double lines = Math.Ceiling((position / unit) - 0.000001);
        lines = Math.Max(0, lines);
        return lines * unit;
    }
}
