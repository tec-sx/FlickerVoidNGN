using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Dialogue;

/// <summary>One option of a choice node: its text, when it can be taken (failing, it shows locked with the failed condition's text) and what taking it does.</summary>
public sealed class ChoiceOption
{
    public LocalizedText Text;
    public ConditionSet Conditions = ConditionSet.Empty;
    public EffectList Effects = EffectList.Empty;

    /// <summary>A failed option is left out instead of shown locked.</summary>
    public bool HideLocked;
}
