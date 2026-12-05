using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Animation.Logic;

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
