using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>A question with a yes or no answer, written in a data file. Kits add their own kinds to <see cref="RuleTypes"/>. Pattern: Specification.</summary>
public abstract class Condition
{
    /// <summary>What the player is shown when it fails, if anything.</summary>
    public LocalizedText FailureText;

    public abstract bool Evaluate(in RuleContext context);
}
