using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tasks;

/// <summary>
/// The effect "playTimeline": the instigator plays a timeline of its setup toward the target, <c>{ "type": "playTimeline",
/// "timeline": "Use.Door" }</c>, or the target toward the instigator with <c>"on": "target"</c>. Nothing waits for it to end.
/// </summary>
public sealed class PlayTimelineEffect : Effect
{
    public const string Name = "playTimeline";

    private readonly AnimationManager _animation;

    public string Timeline = "";

    /// <summary>Who plays it; the other plays the part of what it is played toward.</summary>
    public RuleSubjectType By = RuleSubjectType.Instigator;

    public PlayTimelineEffect(AnimationManager animation)
    {
        _animation = animation;
    }

    public override void Apply(in RuleContext context)
    {
        Entity player = context.Instigator;
        Entity target = context.Target;
        if (By == RuleSubjectType.Target)
        {
            player = context.Target;
            target = context.Instigator;
        }

        if (player.IsNone || !_animation.Animators.Has(player))
        {
            return;
        }

        _animation.Timelines.Play(player, Timeline, target);
    }

    internal static PlayTimelineEffect Read(AnimationManager animation, JsonElement data)
    {
        PlayTimelineEffect effect = new PlayTimelineEffect(animation);
        FieldReader fields = FieldReader.Silent(data);
        effect.Timeline = fields.Text("timeline"u8, "");
        if (effect.Timeline.Length == 0)
        {
            throw new InvalidDataException("A playTimeline effect names its timeline.");
        }

        string on = fields.Text("on"u8, "instigator");
        if (string.Equals(on, "target", StringComparison.OrdinalIgnoreCase))
        {
            effect.By = RuleSubjectType.Target;
        }

        return effect;
    }
}
