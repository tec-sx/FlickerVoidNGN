namespace Straylight.Engine.Managers.Graphics.Commands;

/// <summary>
/// How long the GPU took over the work recorded inside a named timer, and when it started, in milliseconds after the first timer
/// of its submission started; its depth counts the timers it is nested in.
/// </summary>
public readonly struct GpuTiming
{
    public readonly string Name;
    public readonly int Depth;
    public readonly double StartMilliseconds;
    public readonly double Milliseconds;

    public GpuTiming(string name, int depth, double startMilliseconds, double milliseconds)
    {
        Name = name;
        Depth = depth;
        StartMilliseconds = startMilliseconds;
        Milliseconds = milliseconds;
    }
}
