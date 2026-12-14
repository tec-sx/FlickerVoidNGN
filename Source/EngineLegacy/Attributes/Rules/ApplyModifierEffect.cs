using Arch.Core;

using FlickerVoid.EngineLegacy.Attributes.Modifiers;
using FlickerVoid.EngineLegacy.Attributes.Values;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Attributes.Rules;

/// <summary>Puts a modifier (a perk, a status, an outfit bonus) on the subject, the instigator by default, until something removes it.</summary>
public sealed class ApplyModifierEffect : Effect
{
    [ContentFile(".fvdata", DataType = "modifier")]
    public string Modifier { get; set; } = string.Empty;

    public ContextEntity Subject { get; set; }

    public override string Describe()
    {
        string name = AttributeContext.FileName(Modifier);
        return $"Apply {name}";
    }

    public override void Apply(ConditionContext context)
    {
        ModifierDefinition? modifier = AttributeContext.LoadModifier(context, Modifier);
        if (modifier is not null && AttributeContext.TryGetOwner(context, Subject, out AttributeSystem attributes, out Entity owner))
        {
            attributes.ApplyModifier(owner, modifier);
        }
    }
}
