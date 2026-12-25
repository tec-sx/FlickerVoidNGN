using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// One option of a choice node: its text, when it can be taken (failing, it shows locked with what it needs), the check rolled as it is
/// taken, if any, and what taking it does, passed or failed.
/// </summary>
public sealed class ChoiceOption : Requirement
{
    public LocalizedText Text;
    public EffectList Effects = EffectList.Empty;
    public EffectList FailedEffects = EffectList.Empty;

    /// <summary>One that can't be taken is left out instead of shown locked.</summary>
    public bool HideLocked;
}
