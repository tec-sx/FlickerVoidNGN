using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Timelines;

/// <summary>Adds one to its fact when the Hero acts on the Door, so tests see a timeline's event applied its effects, and for whom.</summary>
internal sealed class CountEffect : Effect
{
    public Tag Fact { get; set; }

    public override void Apply(ConditionContext context)
    {
        bool byHero = context.Instigator is not null && context.Instigator.TryGet(out EntityName hero) && hero.Value == "Hero";
        bool onDoor = context.Target is not null && context.Target.TryGet(out EntityName door) && door.Value == "Door";
        if (byHero && onDoor)
        {
            context.Facts.AddFact(Fact);
        }
    }
}
