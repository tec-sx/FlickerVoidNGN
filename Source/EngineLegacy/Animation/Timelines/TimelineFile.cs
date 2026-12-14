using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A timeline of a setup, Mannequin's fragment: clips on lanes bound to the characters and objects it plays on, procedural clips
/// beside them (warps, looks, reaches, attachments, sounds) and events, so one action's parts, or several characters, stay in step.
/// </summary>
public sealed class TimelineFile
{
    /// <summary>Who and what it plays on, by the names its lanes bind to.</summary>
    public List<TimelineBinding> Bindings { get; set; } = [];

    public List<TimelineLane> Lanes { get; set; } = [];

    /// <summary>Where its player stands before it plays; null when it doesn't care.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TimelineStance? Stance { get; set; }

    /// <summary>The tag the player holds while it plays, which the setup's machines and motion maps can read; none holds nothing.</summary>
    public Tag Motion { get; set; }

    /// <summary>Whether its scopes go back to what played in them at its end, or hold its last poses until it is stopped.</summary>
    public TimelineEnd AtEnd { get; set; } = TimelineEnd.Return;

    /// <summary>Whether the game may cut it short.</summary>
    public bool CanBeCut { get; set; } = true;

    /// <summary>The event after which it can no longer be cut, as once the door is pushed; empty while it lasts.</summary>
    public string CutUntil { get; set; } = "";
}
