namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Has the character look at a place while it lasts, over whatever the game gives it to look at.</summary>
public sealed class LookClip : TimelineClip
{
    public TimelinePlace Target { get; set; } = new();
}
