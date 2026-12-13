using FlickerVoid.EngineLegacy.Gameplay.Conditions;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// A moment of a timeline, sent as the lane's entity's animation event when it is passed, with the effects it applies then (the
/// player acting, the lane's entity acted on), as a door's toggle when the hand pushes it.
/// </summary>
public sealed class TimelineEvent
{
    public string Name { get; set; } = "";

    public float Time { get; set; }

    public List<Effect> Effects { get; set; } = [];
}
