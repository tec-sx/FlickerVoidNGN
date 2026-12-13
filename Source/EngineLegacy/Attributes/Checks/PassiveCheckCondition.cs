using FlickerVoid.EngineLegacy.Attributes.Rules;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Attributes.Checks;

/// <summary>Passes when the check would succeed for the instigator without rolling.</summary>
public sealed class PassiveCheckCondition : Condition
{
    [ContentFile(".fvdata", DataType = "check")]
    public string Definition { get; set; } = string.Empty;

    public int Difficulty { get; set; } = 10;

    public override string Describe()
    {
        string name = AttributeContext.FileName(Definition);
        return $"{name} check ({Difficulty})";
    }

    protected override bool Evaluate(ConditionContext context)
    {
        CheckDefinition? check = AttributeContext.Load<CheckDefinition>(context, Definition);
        CheckSystem? checks = context.GetService<CheckSystem>();
        if (check is null || checks is null)
        {
            return false;
        }

        CheckResult result = checks.Preview(check, context, Difficulty);
        return result.Success;
    }
}
