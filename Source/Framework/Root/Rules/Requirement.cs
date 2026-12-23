using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>
/// The one shape that gates a dialogue choice, an offer or an ability: conditions, and a check some kit knows how to roll. What it
/// gates may derive from it, so its file names the three fields beside its own.
/// </summary>
public class Requirement
{
    public ConditionSet Conditions = ConditionSet.Empty;

    /// <summary>A check some kit knows how to roll (<see cref="RuleTypes.Checks"/>); none: the conditions alone decide.</summary>
    public Tag Check;

    /// <summary>What it says it needs when the failed condition says nothing itself, or its check is shut.</summary>
    public LocalizedText Needs;

    /// <summary>Whether it can be tried now: the conditions hold and the check, if any, is open. <paramref name="needs"/> says what is lacking when not.</summary>
    public bool CanTry(in RuleContext context, CheckRoller? roller, out LocalizedText needs)
    {
        needs = LocalizedText.Empty;
        Condition? failed = Conditions.FindFailed(in context);
        if (failed is null && (Check.IsNone || roller is null || roller.CanTry(Check, in context)))
        {
            return true;
        }

        needs = Needs;
        if (failed is not null && !failed.FailureText.IsEmpty)
        {
            needs = failed.FailureText;
        }

        return false;
    }

    /// <summary>Tries it: refused when it can't be tried, else passed or failed as its check is rolled. With no check, or nothing that rolls one, it passes.</summary>
    public RequirementOutcomeType Try(in RuleContext context, CheckRoller? roller)
    {
        LocalizedText needs;
        if (!CanTry(in context, roller, out needs))
        {
            return RequirementOutcomeType.Refused;
        }

        if (Check.IsNone || roller is null || roller.Roll(Check, in context))
        {
            return RequirementOutcomeType.Passed;
        }

        return RequirementOutcomeType.Failed;
    }
}
