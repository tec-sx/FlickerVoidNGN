using Arch.Core;

using FlickerVoid.EngineLegacy.Abilities.Activation;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Abilities.Rules;

/// <summary>
/// Sends a gameplay event from the context's instigator to the subject's abilities (the instigator's by default) about the context's
/// other entity, which starts the abilities it triggers, as Unreal's Activate Ability effect does: an offer starting the interactor's
/// ability on the interactable.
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

        Entity instigator = Entity.Null;
        if (context.GetEntity(ContextEntity.Instigator) is WorldEntityView view)
        {
            instigator = view.Entity;
        }

        GameplayEvent sent = new(Event, instigator, target);
        abilities.SendEvent(owner, sent);
    }
}
