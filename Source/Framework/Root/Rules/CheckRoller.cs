namespace Straylight.Framework.Rules;

/// <summary>What rolls the check a <see cref="Requirement"/> names: a kit gives one to <see cref="RuleTypes.Checks"/>. Pattern: Strategy.</summary>
public abstract class CheckRoller
{
    /// <summary>Whether the check is open to this context: not shut by how it went before.</summary>
    public abstract bool CanTry(Tag check, in RuleContext context);

    /// <summary>Rolls the check, or gives the outcome kept from before; true when it passed.</summary>
    public abstract bool Roll(Tag check, in RuleContext context);
}
