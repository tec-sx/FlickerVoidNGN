using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Attributes.Rolls;

/// <summary>
/// What helps or hinders a check while its conditions hold, shown by its name: <c>{ "name": { ... }, "value": 1, "advantage": 1,
/// "conditions": [ ... ] }</c>. With an advantage of 1 the dice are rolled twice and the better counts, with -1 the worse.
/// </summary>
public sealed class CheckBonus
{
    public LocalizedText Name;
    public ConditionSet Conditions = ConditionSet.Empty;

    [EditRange(-1000, 1000)]
    public float Value;

    [EditRange(-1, 1)]
    public int Advantage;
}
