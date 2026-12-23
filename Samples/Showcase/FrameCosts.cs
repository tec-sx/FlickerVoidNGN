using System;
using System.Globalization;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Framework;

namespace Straylight.Samples.Showcase;

/// <summary>What each part of a level's frame costs: the game's on the processor, averaged once the level has settled, and the renderer's on both.</summary>
public sealed class FrameCosts
{
    private const int SettlingFrames = 30;
    private const double LeastShown = 0.005;

    private readonly string[] _names = new string[RenderProfile.MostRows];
    private readonly double[] _sums = new double[RenderProfile.MostRows];
    private int _count;
    private int _frames;

    public void Add(FrameProfile profile)
    {
        _frames++;
        if (_frames <= SettlingFrames)
        {
            return;
        }

        for (int i = 0; i < profile.Count; i++)
        {
            string name = profile.GetName(i);
            int row = Array.IndexOf(_names, name, 0, _count);
            if (row < 0)
            {
                if (_count == _names.Length)
                {
                    continue;
                }

                row = _count;
                _names[row] = name;
                _count++;
            }

            _sums[row] += profile.GetMilliseconds(i);
        }
    }

    public void Print(RenderProfile renderer)
    {
        int measured = Math.Max(_frames - SettlingFrames, 1);
        Console.WriteLine("The frame's parts on the processor, over " + measured + " frames, in milliseconds a frame:");
        double all = 0;
        for (int i = 0; i < _count; i++)
        {
            double part = _sums[i] / measured;
            all += part;
            if (part >= LeastShown)
            {
                Console.WriteLine("  " + _names[i].PadRight(26) + Format(part));
            }
        }

        Console.WriteLine("  " + "all".PadRight(26) + Format(all));
        Console.WriteLine("The renderer, over its last " + renderer.Window + " frames (CPU, GPU):");
        ReadOnlySpan<string> names = renderer.Names;
        ReadOnlySpan<int> depths = renderer.Depths;
        ReadOnlySpan<double> cpu = renderer.CpuMilliseconds;
        ReadOnlySpan<double> gpu = renderer.GpuMilliseconds;
        for (int i = 0; i < renderer.Count; i++)
        {
            string name = new string(' ', 2 + (depths[i] * 2)) + names[i];
            Console.WriteLine(name.PadRight(28) + Format(cpu[i]) + Format(gpu[i]));
        }

        Console.WriteLine("  " + "whole frame".PadRight(26) + Format(renderer.FrameCpuMilliseconds) + Format(renderer.FrameGpuMilliseconds));
    }

    private static string Format(double milliseconds)
    {
        string text = milliseconds.ToString("0.000", CultureInfo.InvariantCulture);
        return text.PadLeft(10);
    }
}
