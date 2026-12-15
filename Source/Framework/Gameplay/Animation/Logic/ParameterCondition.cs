using System.Text.Json;

using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>A parameter of the character compared with a value: <c>{ "type": "parameter", "parameter": "Speed", "compare": "greater", "value": 0.1 }</c>.</summary>
public sealed class ParameterCondition : AnimationCondition
{
    public string Parameter = "";

    public CompareType Compare = CompareType.Greater;

    public float Value;

    public override bool Evaluate(IAnimationView view)
    {
        float current = view.GetParameter(Parameter);
        return Comparison.Holds(Compare, current, Value);
    }

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Parameter = reader.ReadString(data, "parameter", Parameter);
        Compare = reader.ReadEnum(data, "compare", Compare);
        Value = reader.ReadFloat(data, "value", Value);
    }
}
