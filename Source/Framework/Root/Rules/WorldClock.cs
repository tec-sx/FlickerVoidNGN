using System;

namespace Straylight.Framework.Rules;

/// <summary>The time of day in the game's world. It runs by itself at its speed, actions may move it on, and it is saved.</summary>
public sealed class WorldClock
{
    // The last hour of the day a float holds: what lies between it and 24 would round up to 24.
    private const float LastHour = 23.999998f;

    /// <summary>Game hours for each real hour; 0 holds the clock.</summary>
    public float Speed;

    private double _hour;
    private int _day;

    /// <summary>From 0 up to, not including, 24.</summary>
    public float Hour
    {
        get
        {
            return Math.Min((float)_hour, LastHour);
        }
    }

    public int Day
    {
        get
        {
            return _day;
        }
    }

    public void Set(int day, float hour)
    {
        _day = day;
        _hour = 0;
        Advance(hour);
    }

    /// <summary>Moves the clock on, into the next days when it passes midnight; hours that are not finite or not above 0 leave it.</summary>
    public void Advance(float hours)
    {
        if (hours <= 0 || !float.IsFinite(hours))
        {
            return;
        }

        double hour = _hour + hours;
        double days = Math.Floor(hour / 24);
        _day = (int)Math.Min(_day + days, int.MaxValue);
        _hour = hour % 24;
    }

    /// <summary>Once a frame while playing, with the frame's game seconds.</summary>
    public void Update(float seconds)
    {
        Advance(seconds / 3600f * Speed);
    }
}
