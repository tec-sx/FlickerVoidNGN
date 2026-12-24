using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Tree;

/// <summary>The states an element has to be in for a rule to hold, the element told from the one the rule speaks of.</summary>
internal struct PlanNeed
{
    /// <summary>How many lists' items to go out of, 0 for an element made along with this one.</summary>
    public int Outward;

    /// <summary>The element, as its block counts them.</summary>
    public int Local;

    public ElementStates States;
}
