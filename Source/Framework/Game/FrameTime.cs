namespace Straylight.Framework;

/// <summary>What a system is handed each frame.</summary>
public readonly struct FrameTime
{
    /// <summary>The frame's game seconds: zero while paused or not playing.</summary>
    public readonly float Seconds;

    /// <summary>The frame's seconds by the clock, paused or not.</summary>
    public readonly float UnscaledSeconds;

    /// <summary>Game seconds since the game was made.</summary>
    public readonly double Total;

    /// <summary>The frame's number, from 1.</summary>
    public readonly long Frame;

    public FrameTime(float seconds, float unscaledSeconds, double total, long frame)
    {
        Seconds = seconds;
        UnscaledSeconds = unscaledSeconds;
        Total = total;
        Frame = frame;
    }
}
