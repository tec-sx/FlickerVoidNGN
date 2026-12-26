using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>The states an element or one around it has to be in for a rule to hold.</summary>
public readonly struct StyleNeed
{
    /// <summary>The element, as the template counts them.</summary>
    public readonly int Node;

    public readonly ElementStates States;

    public StyleNeed(int node, ElementStates states)
    {
        Node = node;
        States = states;
    }
}
