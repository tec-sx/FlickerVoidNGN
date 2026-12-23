using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Tests;

/// <summary>Rolls every check as a test says, and counts the rolls.</summary>
public sealed class FixedRoller : CheckRoller
{
    public bool Passes { get; set; }

    public bool IsShut { get; set; }

    public int Rolls { get; private set; }

    public override bool CanTry(Tag check, in RuleContext context)
    {
        return !IsShut;
    }

    public override bool Roll(Tag check, in RuleContext context)
    {
        Rolls++;
        return Passes;
    }
}
