using Arch.Core;

using FlickerVoid.Engine.Abilities.Activation;
using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Abilities.Rules;

/// <summary>
/// Sends a gameplay event to the subject's abilities (the instigator by default) about the context's other entity, which starts the
/// abilities it triggers, as Unreal's Activate Ability effect does: an offer starting the interactor's ability on the interactable.
/// </summary>
public sealed class SendGameplayEventEffect : Effect
{
    public Tag Event { get; set; }

    public ContextEntity Subject { get; set; }

    public override string Describe() => $"Send {Event}";

    public override void Apply(ConditionContext context)
    {
        if (!Event.IsValid || !AbilityRuleContext.TryGetOwner(context, Subject, out AbilitySystem abilities, out Entity owner, out Entity target))
        {
            return;
        }

        GameplayEvent sent = new(Event, owner, target);
        abilities.SendEvent(owner, sent);
    }
}
