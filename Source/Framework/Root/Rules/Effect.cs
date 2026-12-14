namespace Straylight.Framework.Rules;

/// <summary>A change to the game, written in a data file. Kits add their own kinds to <see cref="RuleTypes"/>. Pattern: Command.</summary>
public abstract class Effect
{
    public abstract void Apply(in RuleContext context);
}
