using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>The character holds the tag or one below it: <c>{ "type": "animationTag", "tag": "Status.Drunk" }</c>.</summary>
public sealed class AnimationTagCondition : AnimationCondition
{
    public Tag Tag;

    public override bool Evaluate(IAnimationView view)
    {
        return view.HasTag(Tag);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Tag = reader.ReadTag(data, "tag", Tag);
    }
}
