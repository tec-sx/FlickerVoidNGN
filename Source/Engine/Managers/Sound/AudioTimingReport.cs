using System;

namespace Straylight.Engine.Managers.Sound;

/// <summary>
/// How the device's sound thread kept up since the last report: the times it asked for sound, how many of those came so late that
/// what it had queued may have run out (heard as a crackle), the longest wait between two, the longest the mixer took to fill one,
/// and the share of the sound's own time spent mixing it.
/// </summary>
public readonly struct AudioTimingReport
{
    public readonly long Callbacks;
    public readonly long Late;
    public readonly TimeSpan LongestGap;
    public readonly TimeSpan LongestRender;
    public readonly double Load;

    public AudioTimingReport(long callbacks, long late, TimeSpan longestGap, TimeSpan longestRender, double load)
    {
        Callbacks = callbacks;
        Late = late;
        LongestGap = longestGap;
        LongestRender = longestRender;
        Load = load;
    }
}
