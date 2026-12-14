using System;

namespace Straylight.Framework.Rules;

/// <summary>Several conditions that must all, or any, hold. An empty set holds.</summary>
public sealed class ConditionSet
{
    public static readonly ConditionSet Empty = new ConditionSet();

    public Condition[] Conditions = Array.Empty<Condition>();
    public ConditionModeType Mode;

    public bool Evaluate(in RuleContext context)
    {
        Condition[] conditions = Conditions;
        if (conditions.Length == 0)
        {
            return true;
        }

        if (Mode == ConditionModeType.Any)
        {
            for (int i = 0; i < conditions.Length; i++)
            {
                if (conditions[i].Evaluate(in context))
                {
                    return true;
                }
            }

            return false;
        }

        for (int i = 0; i < conditions.Length; i++)
        {
            if (!conditions[i].Evaluate(in context))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The first condition that fails, for its failure text; null when the set holds.</summary>
    public Condition? FindFailed(in RuleContext context)
    {
        if (Evaluate(in context))
        {
            return null;
        }

        Condition[] conditions = Conditions;
        for (int i = 0; i < conditions.Length; i++)
        {
            if (!conditions[i].Evaluate(in context))
            {
                return conditions[i];
            }
        }

        return null;
    }
}
