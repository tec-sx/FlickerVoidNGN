using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>The character holds the tag or one below it (<c>Conversation</c>, <c>Status.Drunk</c>).</summary>
public sealed class AnimationTagCondition : Condition
{
    public Tag Tag { get; set; }

    public override string Describe() => Tag.ToString();

    protected override bool Evaluate(ConditionContext context)
    {
        IAnimationView? view = context.GetService<IAnimationView>();
        return view is not null && view.HasTag(Tag);
    }
}
