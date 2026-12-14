using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>Plays a timeline of a character's setup on it: the named character, else whoever acts, toward the named entity, else what is acted on.</summary>
public sealed class PlayTimelineEffect : Effect
{
    /// <summary>The timeline's name in the player's setup, such as <c>Use.Door</c>.</summary>
    public string Timeline { get; set; } = string.Empty;

    /// <summary>The name of the character that plays it; empty takes whoever acts.</summary>
    [EntityReference]
    public string Player { get; set; } = string.Empty;

    /// <summary>The name of what it is played toward; empty takes what is acted on.</summary>
    [EntityReference]
    public string Target { get; set; } = string.Empty;

    public override void Apply(ConditionContext context)
    {
        AnimationSystem? animation = context.GetService<AnimationSystem>();
        if (animation is null)
        {
            return;
        }

        Entity player = TimelineStarts.Find(animation, Player, context.Instigator);
        Entity target = TimelineStarts.Find(animation, Target, context.Target);
        animation.PlayTimeline(player, Timeline, target);
    }

    public override string Describe() => $"Play {Timeline}";
}
