using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>The one shape that gates a dialogue choice, an offer or an ability: conditions, and a check some kit knows how to roll.</summary>
public sealed class Requirement
{
    public ConditionSet Conditions = ConditionSet.Empty;

    /// <summary>A check some kit knows how to roll; none: the conditions alone decide.</summary>
    public Tag Check;

    /// <summary>What a locked choice says it needs.</summary>
    public LocalizedText Needs;
}
