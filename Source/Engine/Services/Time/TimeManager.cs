using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Straylight.Engine.Services.Time;

/// <summary>
/// The real clock and the count of frames. It reads the processor's counter once a frame; a test makes it manual and moves it by hand.
/// Fixed steps, pauses and the world's day and hour are game time and belong to Framework.
/// </summary>
public sealed class TimeManager
{
    /// <summary>A longer frame, such as a hitch or a breakpoint, counts as this long unless set otherwise.</summary>
    public static readonly TimeSpan DefaultMaxElapsed = TimeSpan.FromMilliseconds(500);

    /// <summary>Where the frame's time went, for the debug pages.</summary>
    public readonly FrameTimes Times;

    private readonly bool _manual;
    private long _lastTimestamp;
    private long _pendingTicks;
    private TimeSpan _elapsed;
    private float _elapsedSeconds;
    private TimeSpan _total;
    private long _frameCount;
    private TimeSpan _maxElapsed;
    private bool _wasClamped;

    public TimeManager(bool manual)
    {
        _manual = manual;
        _lastTimestamp = Stopwatch.GetTimestamp();
        _maxElapsed = DefaultMaxElapsed;
        Times = new FrameTimes();
    }

    public bool IsManual => _manual;

    /// <summary>The last frame's time.</summary>
    public TimeSpan Elapsed => _elapsed;

    /// <summary>The last frame's time in seconds, worked out once a frame so that no caller divides.</summary>
    public float ElapsedSeconds => _elapsedSeconds;

    /// <summary>Every frame's time added up.</summary>
    public TimeSpan Total => _total;

    /// <summary>Frames begun so far; the first frame is 1.</summary>
    public long FrameCount => _frameCount;

    /// <summary>Whether the last frame was longer than <see cref="MaxElapsed"/> and counted as that.</summary>
    public bool WasClamped => _wasClamped;

    public TimeSpan MaxElapsed
    {
        get => _maxElapsed;
        set { _maxElapsed = value; }
    }

    /// <summary>The processor's counter now, for measuring a part of the frame with <see cref="GetMilliseconds"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static long GetTimestamp()
    {
        return Stopwatch.GetTimestamp();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double GetMilliseconds(long start, long end)
    {
        return (end - start) * TickMilliseconds;
    }

    /// <summary>Reads the clock: the time since the last frame began becomes this frame's.</summary>
    public void BeginFrame()
    {
        _frameCount++;
        long ticks;
        if (_manual)
        {
            ticks = _pendingTicks;
            _pendingTicks = 0;
            _wasClamped = false;
        }
        else
        {
            long now = Stopwatch.GetTimestamp();
            TimeSpan measured = Stopwatch.GetElapsedTime(_lastTimestamp, now);
            _lastTimestamp = now;
            ticks = measured.Ticks;
            _wasClamped = ticks > _maxElapsed.Ticks;
            if (_wasClamped)
            {
                ticks = _maxElapsed.Ticks;
            }
        }

        _elapsed = new TimeSpan(ticks);
        _elapsedSeconds = (float)(ticks * SecondsPerTick);
        _total += _elapsed;
    }

    /// <summary>Takes the frame's parts into the averages.</summary>
    public void EndFrame()
    {
        Times.EndFrame();
    }

    /// <summary>Manual clocks only: moves the clock, so the next frame is this much longer.</summary>
    public void Advance(TimeSpan time)
    {
        if (!_manual)
        {
            throw new InvalidOperationException("Only a manual clock is moved by hand.");
        }

        _pendingTicks += time.Ticks;
    }

    private const double SecondsPerTick = 1.0 / TimeSpan.TicksPerSecond;

    private static readonly double TickMilliseconds = 1000.0 / Stopwatch.Frequency;
}
