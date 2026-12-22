using System;
using System.Collections.Generic;
using Straylight.Framework;

namespace Straylight.Samples.Courtyard;

/// <summary>The time of each of the frame's marks over a whole run, so one slow frame shows as that and not as what a frame costs.</summary>
public sealed class MarkTimes
{
    private readonly List<string> _names = new List<string>();
    private readonly List<FrameTimes> _times = new List<FrameTimes>();

    public void Add(int frame, FrameProfile profile)
    {
        for (int i = 0; i < profile.Count; i++)
        {
            string name = profile.GetName(i);
            int row = _names.IndexOf(name);
            if (row < 0)
            {
                row = _names.Count;
                _names.Add(name);
                _times.Add(new FrameTimes());
            }

            double milliseconds = profile.GetMilliseconds(i);
            _times[row].Add(frame, milliseconds);
        }
    }

    public void Print()
    {
        Console.WriteLine("Each part of the frame on the CPU, in milliseconds (average, 99th percentile, worst, the worst's frame):");
        for (int i = 0; i < _names.Count; i++)
        {
            Console.WriteLine("  " + _names[i].PadRight(16) + _times[i].DescribeRow());
        }
    }
}
