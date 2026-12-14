using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Gameplay.Facts;

/// <summary>Sets, adds to or removes a fact.</summary>
public sealed class FactEffect : Effect
{
    public Tag Fact { get; set; }

    public FactWrite Write { get; set; } = FactWrite.Set;

    /// <summary>Unused by Remove.</summary>
    public int Value { get; set; } = 1;

    public override void Apply(ConditionContext context)
    {
        switch (Write)
        {
            case FactWrite.Set:
                context.Facts.SetFact(Fact, Value);
                break;
            case FactWrite.Add:
                context.Facts.AddFact(Fact, Value);
                break;
            case FactWrite.Remove:
                context.Facts.RemoveFact(Fact);
                break;
        }
    }

    public override string Describe()
    {
        switch (Write)
        {
            case FactWrite.Set:
                return $"{Fact} = {Value}";
            case FactWrite.Add:
                return $"{Fact} += {Value}";
            default:
                return $"Remove {Fact}";
        }
    }
}
