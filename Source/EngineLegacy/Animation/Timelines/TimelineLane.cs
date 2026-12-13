namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A row of a timeline: clips of one kind, or events, for one bound entity; a play lane plays into one of its scopes.</summary>
public sealed class TimelineLane
{
    /// <summary>The binding whose entity the lane plays on.</summary>
    public string Binding { get; set; } = "";

    public TimelineLaneKind Kind { get; set; }

    /// <summary>The scope a play lane plays into.</summary>
    public string Scope { get; set; } = "";

    public List<TimelineClip> Clips { get; set; } = [];

    public List<TimelineEvent> Events { get; set; } = [];
}
