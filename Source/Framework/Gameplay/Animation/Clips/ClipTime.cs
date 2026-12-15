using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Moves a clip's play time on, wrapping when it loops and holding at its end when it doesn't, and finds the events passed: an
/// update covers the times from where it starts up to where it ends, so every event is sent once a loop.
/// </summary>
internal static class ClipTime
{
    /// <summary>
    /// The time <paramref name="seconds"/> later at the rate, adding the events passed and giving how often a loop passed its end;
    /// going backwards passes no events, and a loop passing its start counts negative wraps.
    /// </summary>
    public static float Step(Clip clip, bool loop, float time, float seconds, float rate, List<PassedClipEvent> events, out int wraps)
    {
        wraps = 0;
        float duration = clip.Duration;
        if (duration <= 0)
        {
            return 0;
        }

        float advance = seconds * rate;
        if (advance <= 0)
        {
            float moved = time + advance;
            if (loop)
            {
                float turns = MathF.Floor(moved / duration);
                wraps = Math.Max((int)turns, -2);
                return Wrap(moved, duration);
            }

            return Math.Clamp(moved, 0, duration);
        }

        if (loop)
        {
            return StepLooping(clip, time, advance, rate, events, out wraps);
        }

        return StepOnce(clip, time, advance, rate, events);
    }

    private static float StepOnce(Clip clip, float time, float advance, float rate, List<PassedClipEvent> events)
    {
        float duration = clip.Duration;
        if (time >= duration)
        {
            return duration;
        }

        float end = time + advance;
        if (end < duration)
        {
            AddEvents(clip, time, end, false, 0, rate, events);
            return end;
        }

        AddEvents(clip, time, duration, true, 0, rate, events);
        return duration;
    }

    private static float StepLooping(Clip clip, float time, float advance, float rate, List<PassedClipEvent> events, out int wraps)
    {
        wraps = 0;
        float duration = clip.Duration;
        float start = Wrap(time, duration);
        float end = start + advance;
        float loops = MathF.Floor(end / duration);
        if (loops > 2)
        {
            end -= (loops - 2) * duration;
        }

        float delay = 0;
        while (end >= duration)
        {
            AddEvents(clip, start, duration, true, delay, rate, events);
            delay += (duration - start) / rate;
            end -= duration;
            start = 0;
            wraps++;
        }

        AddEvents(clip, start, end, false, delay, rate, events);
        return end;
    }

    /// <summary>Adds the events from <paramref name="from"/> up to <paramref name="to"/>, and at it when <paramref name="inclusive"/>.</summary>
    private static void AddEvents(Clip clip, float from, float to, bool inclusive, float delay, float rate, List<PassedClipEvent> events)
    {
        foreach (ClipEvent clipEvent in clip.Events)
        {
            float time = clipEvent.Time;
            bool passed = time >= from && (time < to || (inclusive && time <= to));
            if (passed)
            {
                float reached = delay + ((time - from) / rate);
                PassedClipEvent passedEvent = new PassedClipEvent(clipEvent.Name, clip.Name, reached);
                events.Add(passedEvent);
            }
        }
    }

    private static float Wrap(float time, float duration)
    {
        float wrapped = time % duration;
        if (wrapped < 0)
        {
            return wrapped + duration;
        }

        return wrapped;
    }
}
