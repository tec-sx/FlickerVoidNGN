using System;
using System.Diagnostics;

using Straylight.Engine.Managers.Threads;

namespace Straylight.Engine.Managers.Sound.Clips;

/// <summary>
/// Makes the samples of the clips that are not whole yet, a step of each in turn, so many asked for at once are all ahead of what is
/// heard. It ends after a tenth of a second, to let other background jobs run, and goes on at the Sound Manager's next Update.
/// </summary>
internal sealed class ClipFillJob : BackgroundJob
{
    private const double MostSeconds = 0.1;

    private readonly ClipStore _store;

    public ClipFillJob(ClipStore store)
    {
        _store = store;
    }

    protected override void Execute()
    {
        long started = Stopwatch.GetTimestamp();
        TimeSpan elapsed = TimeSpan.Zero;
        SoundClip? clip = _store.TakeNextToFill();
        while (clip != null)
        {
            clip.FillStep();
            elapsed = Stopwatch.GetElapsedTime(started);
            if (elapsed.TotalSeconds >= MostSeconds)
            {
                return;
            }

            clip = _store.TakeNextToFill();
        }
    }
}
