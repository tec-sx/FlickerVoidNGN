using Arch.Core;

using FlickerVoid.EngineLegacy.Attributes.Modifiers;
using FlickerVoid.EngineLegacy.Attributes.Values;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Attributes.Rules;

/// <summary>Takes every instance of a modifier off the subject, the instigator by default, such as a status that ends with a quest step.</summary>
public sealed class RemoveModifierEffect : Effect
{
    [ContentFile(".fvdata", DataType = "modifier")]
    public string Modifier { get; set; } = string.Empty;

    public ContextEntity Subject { get; set; }

    public override string Describe()
    {
        string name = AttributeContext.FileName(Modifier);
        return $"Remove {name}";
    }

    public override void Apply(ConditionContext context)
    {
        ModifierDefinition? modifier = AttributeContext.LoadModifier(context, Modifier);
        if (modifier is not null && AttributeContext.TryGetOwner(context, Subject, out AttributeSystem attributes, out Entity owner))
        {
            attributes.RemoveModifiers(owner, modifier);
        }
    }
}
