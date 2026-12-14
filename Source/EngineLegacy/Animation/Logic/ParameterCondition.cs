using System.Globalization;

using FlickerVoid.EngineLegacy.Gameplay.Conditions;

namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>A parameter of the character compared with a value (<c>Move.Speed &gt; 0.1</c>).</summary>
public sealed class ParameterCondition : Condition
{
    public string Parameter { get; set; } = "";

    public Compare Compare { get; set; } = Compare.Greater;

    public float Value { get; set; }

    public override string Describe() => $"{Parameter} {Compare.ToSymbol()} {Value.ToString(CultureInfo.InvariantCulture)}";

    protected override bool Evaluate(ConditionContext context)
    {
        IAnimationView? view = context.GetService<IAnimationView>();
        if (view is null)
        {
            return false;
        }

        float current = view.GetParameter(Parameter);
        return Compare.Test(current, Value);
    }
}
