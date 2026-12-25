using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Straylight.Engine.Graphics.Rendering;

namespace Straylight.Framework;

/// <summary>
/// What a run's frames cost, for <c>--profile</c>: each whole frame and each of its parts on the processor over the run, so one slow frame
/// shows as that and not as what a frame costs, and the renderer's passes on both.
/// </summary>
internal sealed class FrameCosts
{
    private const int NameWidth = 28;
    private const int NumberWidth = 10;

    private readonly int _settling;
    private readonly List<string> _names = new List<string>();
    private readonly List<List<double>> _parts = new List<List<double>>();
    private readonly List<double> _whole = new List<double>();
    private int _frame;
    private long _last;

    /// <summary>The first frames, <paramref name="settling"/> of them, load and compile and are left out.</summary>
    public FrameCosts(int settling)
    {
        _settling = settling;
    }

    public void Add(FrameProfile profile)
    {
        long now = Stopwatch.GetTimestamp();
        double milliseconds = Stopwatch.GetElapsedTime(_last, now).TotalMilliseconds;
        _last = now;
        _frame++;
        if (_frame <= _settling)
        {
            return;
        }

        _whole.Add(milliseconds);
        for (int i = 0; i < profile.Count; i++)
        {
            string name = profile.GetName(i);
            int row = _names.IndexOf(name);
            if (row < 0)
            {
                row = _names.Count;
                _names.Add(name);
                _parts.Add(new List<double>());
            }

            _parts[row].Add(profile.GetMilliseconds(i));
        }
    }

    public void Print(RenderProfile? renderer)
    {
        if (_whole.Count == 0)
        {
            Console.WriteLine("The run ended before its frames could be measured.");
            return;
        }

        Console.WriteLine("Each part of the frame on the processor, over " + _whole.Count + " frames, in milliseconds (average, 99th percentile, worst, the worst's frame):");
        for (int i = 0; i < _names.Count; i++)
        {
            PrintRow(_names[i], _parts[i]);
        }

        PrintRow("from frame to frame", _whole);
        if (renderer is null)
        {
            return;
        }

        Console.WriteLine("The renderer, over its last " + renderer.Window + " frames, in milliseconds a frame (CPU, GPU):");
        ReadOnlySpan<string> names = renderer.Names;
        ReadOnlySpan<int> depths = renderer.Depths;
        ReadOnlySpan<double> cpu = renderer.CpuMilliseconds;
        ReadOnlySpan<double> gpu = renderer.GpuMilliseconds;
        for (int i = 0; i < renderer.Count; i++)
        {
            string name = new string(' ', depths[i] * 2) + names[i];
            Console.WriteLine("  " + name.PadRight(NameWidth) + Format(cpu[i]) + Format(gpu[i]));
        }

        Console.WriteLine("  " + "whole frame".PadRight(NameWidth) + Format(renderer.FrameCpuMilliseconds) + Format(renderer.FrameGpuMilliseconds));
    }

    private void PrintRow(string name, List<double> times)
    {
        double[] sorted = times.ToArray();
        Array.Sort(sorted);
        double total = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            total += sorted[i];
        }

        double worst = sorted[sorted.Length - 1];
        int frame = _settling + times.IndexOf(worst);
        string average = Format(total / sorted.Length);
        string hundredth = Format(sorted[(int)(sorted.Length * 0.99)]);
        string at = frame.ToString(CultureInfo.InvariantCulture);
        Console.WriteLine("  " + name.PadRight(NameWidth) + average + hundredth + Format(worst) + at.PadLeft(NumberWidth));
    }

    private static string Format(double milliseconds)
    {
        string text = milliseconds.ToString("0.000", CultureInfo.InvariantCulture);
        return text.PadLeft(NumberWidth);
    }
}
