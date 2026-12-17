using System;
using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Samples.Courtyard;

/// <summary>Each frame's time by the real clock after the first second, for the stress run's average, its worst and its slowest hundredth.</summary>
public sealed class FrameTimes
{
    private const int SkippedFrames = 60;

    private readonly List<double> _milliseconds = new List<double>();

    public void Add(int frame, double milliseconds)
    {
        if (frame >= SkippedFrames)
        {
            _milliseconds.Add(milliseconds);
        }
    }

    public string Describe()
    {
        int count = _milliseconds.Count;
        if (count == 0)
        {
            return "no frames";
        }

        double[] sorted = _milliseconds.ToArray();
        Array.Sort(sorted);
        double total = 0;
        for (int i = 0; i < count; i++)
        {
            total += sorted[i];
        }

        double average = total / count;
        int hundredth = (int)(count * 0.99);
        if (hundredth >= count)
        {
            hundredth = count - 1;
        }

        double fps = 1000 / average;
        return average.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame on average (" + fps.ToString("0", CultureInfo.InvariantCulture) + " fps), "
            + sorted[hundredth].ToString("0.00", CultureInfo.InvariantCulture) + " ms at the 99th percentile, "
            + sorted[count - 1].ToString("0.00", CultureInfo.InvariantCulture) + " ms the worst";
    }
}
