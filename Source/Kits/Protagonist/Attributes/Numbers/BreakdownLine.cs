using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// One reason a number is what it is, as the player reads it. The counted lines of a breakdown give the number: the sum of what they
/// add, times each product, unless a line sets it, the last of which wins.
/// </summary>
public struct BreakdownLine
{
    /// <summary>The start, an attribute, a modifier, a bonus or a limit.</summary>
    public LocalizedText Name;

    /// <summary>The modifier it is a line of; null for any other line.</summary>
    public ModifierDefinition? Modifier;

    /// <summary>What gave the modifier; none for any other line.</summary>
    public Tag Source;

    public ModifierOpType Op;
    public float Value;
    public BreakdownStateType State;

    /// <summary>A check's bonus that rolls twice: 1 takes the better roll, -1 the worse.</summary>
    public int Advantage;

    public BreakdownLine(LocalizedText name, ModifierOpType op, float value)
    {
        this = default;
        Name = name;
        Op = op;
        Value = value;
    }
}
