using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Tests.Clips;

/// <summary>Makes a clip of one second with events, and steps its time as a play does, keeping the events passed.</summary>
public sealed class ClipTimeTestsBuilder
{
    private readonly List<ClipEvent> _events = new List<ClipEvent>();

    public List<PassedClipEvent> Passed { get; } = new List<PassedClipEvent>();

    public ClipTimeTestsBuilder WithEvent(string name, float time)
    {
        _events.Add(new ClipEvent(name, time));
        return this;
    }

    public Clip Build()
    {
        ClipOptions options = new ClipOptions() { RootMotion = RootMotionMode.None, Events = _events.ToArray() };
        return new ClipCompressorTestsBuilder().WithFrames(31).WithOptions(options).Build();
    }

    /// <summary>Steps the time over the frames, each <paramref name="seconds"/> long, adding up the wraps.</summary>
    public float Play(Clip clip, bool loop, float time, float seconds, int frames, out int wraps)
    {
        wraps = 0;
        for (int frame = 0; frame < frames; frame++)
        {
            time = ClipTime.Step(clip, loop, time, seconds, 1, Passed, out int wrapped);
            wraps += wrapped;
        }

        return time;
    }
}
