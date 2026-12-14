using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>
/// What plays at the start of a motion when it follows another (Idle to Move: a start step), before the motion itself, for the
/// tags it is for; empty <see cref="From"/> or <see cref="To"/> matches any, so a sit down and a stand up are transitions too.
/// </summary>
public sealed class MotionTransition
{
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    public List<Tag> Tags { get; set; } = [];

    public string Plays { get; set; } = "";
}
