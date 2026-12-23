namespace Straylight.Framework.Rules;

/// <summary>A condition written with <c>"not": true</c>: it holds while the one written does not.</summary>
public sealed class NotCondition : Condition
{
    public readonly Condition Inner;

    public NotCondition(Condition inner)
    {
        Inner = inner;
        FailureText = inner.FailureText;
    }

    public override bool Evaluate(in RuleContext context)
    {
        return !Inner.Evaluate(in context);
    }
}
