using System;
using System.Collections.Generic;
using System.Globalization;

namespace Straylight.Samples.Courtyard;

/// <summary>A time measured each frame after the first second: its average, its slowest hundredth, its worst and the frame of that.</summary>
public sealed class FrameTimes
{
    private const int SkippedFrames = 60;

    private readonly List<double> _milliseconds = new List<double>();
    private double _average;
    private double _hundredth;
    private double _worst;
    private int _worstFrame;

    public void Add(int frame, double milliseconds)
    {
        if (frame >= SkippedFrames)
        {
            _milliseconds.Add(milliseconds);
        }
    }

    public string Describe()
    {
        if (_milliseconds.Count == 0)
        {
            return "no frames";
        }

        Measure();
        double fps = 1000 / _average;
        return _average.ToString("0.00", CultureInfo.InvariantCulture) + " ms a frame on average (" + fps.ToString("0", CultureInfo.InvariantCulture) + " fps), "
            + _hundredth.ToString("0.00", CultureInfo.InvariantCulture) + " ms at the 99th percentile, "
            + _worst.ToString("0.00", CultureInfo.InvariantCulture) + " ms the worst";
    }

    /// <summary>The average, the 99th percentile, the worst and its frame, in columns.</summary>
    public string DescribeRow()
    {
        if (_milliseconds.Count == 0)
        {
            return "no frames";
        }

        Measure();
        string average = _average.ToString("0.000", CultureInfo.InvariantCulture);
        string hundredth = _hundredth.ToString("0.000", CultureInfo.InvariantCulture);
        string worst = _worst.ToString("0.000", CultureInfo.InvariantCulture);
        string frame = _worstFrame.ToString(CultureInfo.InvariantCulture);
        return average.PadLeft(9) + hundredth.PadLeft(9) + worst.PadLeft(9) + frame.PadLeft(7);
    }

    private void Measure()
    {
        double[] sorted = _milliseconds.ToArray();
        int count = sorted.Length;
        double total = 0;
        for (int i = 0; i < count; i++)
        {
            total += sorted[i];
        }

        Array.Sort(sorted);
        _average = total / count;
        _hundredth = sorted[(int)(count * 0.99)];
        _worst = sorted[count - 1];
        _worstFrame = SkippedFrames + _milliseconds.IndexOf(_worst);
    }
}
