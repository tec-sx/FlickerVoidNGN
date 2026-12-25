using System.Collections.Generic;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>What one rule says of an element, and when; an element's steps are taken in order, so the last has the last word.</summary>
public sealed class StyleStep
{
    public readonly StyleValue[] Values;

    /// <summary>Where each of them is written.</summary>
    public readonly List<StyleDeclaration> Declarations;

    /// <summary>What has to hold; empty for always.</summary>
    public readonly StyleNeed[] Needs;

    /// <summary>The rule, or null for what the tag itself says.</summary>
    public readonly StyleRule? Rule;

    public StyleStep(StyleValue[] values, List<StyleDeclaration> declarations, StyleNeed[] needs, StyleRule? rule)
    {
        Values = values;
        Declarations = declarations;
        Needs = needs;
        Rule = rule;
    }
}
