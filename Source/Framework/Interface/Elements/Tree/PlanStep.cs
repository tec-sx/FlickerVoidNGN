using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What a rule says of an element beyond what it always is, and when it does.</summary>
internal struct PlanStep
{
    public StyleValue[] Values;

    /// <summary>What has to hold; empty for a rule that always does but comes after one that doesn't.</summary>
    public PlanNeed[] Needs;
}
