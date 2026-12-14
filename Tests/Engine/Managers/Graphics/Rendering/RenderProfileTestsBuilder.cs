using System.Diagnostics;

using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Rendering;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

/// <summary>Builds a profile with the rows Culling, Geometry and Lighting, in that order, and feeds it frames as the renderer does.</summary>
internal sealed class RenderProfileTestsBuilder
{
    public const int Culling = 0;
    public const int Geometry = 1;
    public const int Lighting = 2;

    private static readonly string[] Steps = new string[] { "Culling", "Geometry", "Lighting" };

    private int _window = 2;

    public RenderProfileTestsBuilder WithWindow(int frames)
    {
        _window = frames;
        return this;
    }

    public RenderProfile Build()
    {
        return new RenderProfile(_window, Steps);
    }

    public static long Ticks(double milliseconds)
    {
        return (long)(milliseconds * Stopwatch.Frequency / 1000.0);
    }

    /// <summary>The renderer's frame timer of that length, holding the timers given one level down.</summary>
    public static GpuTiming[] Frame(double milliseconds, params GpuTiming[] nested)
    {
        GpuTiming[] timings = new GpuTiming[nested.Length + 1];
        timings[0] = new GpuTiming(RenderProfile.FrameTimer, 0, 0, milliseconds);
        for (int index = 0; index < nested.Length; index++)
        {
            timings[index + 1] = nested[index];
        }

        return timings;
    }

    public static GpuTiming Timer(string name, int depth, double milliseconds)
    {
        return new GpuTiming(name, depth, 0, milliseconds);
    }
}
