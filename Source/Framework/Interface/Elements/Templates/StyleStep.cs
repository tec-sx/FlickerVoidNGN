using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>What one rule says of an element, and when; an element's steps are taken in order, so the last has the last word.</summary>
public sealed class StyleStep
{
    public readonly StyleValue[] Values;

    /// <summary>What has to hold; empty for always.</summary>
    public readonly StyleNeed[] Needs;

    /// <summary>The rule, or null for what the tag itself says.</summary>
    public readonly StyleRule? Rule;

    public StyleStep(StyleValue[] values, StyleNeed[] needs, StyleRule? rule)
    {
        Values = values;
        Needs = needs;
        Rule = rule;
    }
}
