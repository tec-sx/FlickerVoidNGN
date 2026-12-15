using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>A row of a timeline: clips of one kind, or events, for one bound entity; a play lane plays into one of its scopes.</summary>
public sealed class TimelineLane : IAnimationData
{
    /// <summary>The binding whose entity the lane plays on.</summary>
    public string Binding = "";

    public TimelineLaneKind Kind;

    /// <summary>The scope a play lane plays into.</summary>
    public string Scope = "";

    public List<TimelineClip> Clips = new List<TimelineClip>();

    public List<TimelineEvent> Events = new List<TimelineEvent>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Binding = reader.ReadString(data, "binding", Binding);
        Kind = reader.ReadEnum(data, "kind", Kind);
        Scope = reader.ReadString(data, "scope", Scope);
        Clips = reader.ReadTimelineClips(data, "clips", Clips);
        Events = reader.ReadObjects(data, "events", Events);
    }
}
