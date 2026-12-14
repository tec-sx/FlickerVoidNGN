using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>A timeline a shot plays on a character: on whom, toward what, and when.</summary>
public sealed class ShotTimelinePlay
{
    /// <summary>The name of the character that plays it.</summary>
    [EntityReference]
    public string Player { get; set; } = string.Empty;

    /// <summary>The timeline's name in the player's setup.</summary>
    public string Timeline { get; set; } = string.Empty;

    /// <summary>The name of what it is played toward, if anything.</summary>
    [EntityReference]
    public string Target { get; set; } = string.Empty;

    /// <summary>The marker of the shot's keys it starts at; none starts it as the shot goes live.</summary>
    public Tag Marker { get; set; }
}
