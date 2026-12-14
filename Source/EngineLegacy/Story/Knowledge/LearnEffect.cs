using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Story.Knowledge;

/// <summary>Learns a piece of knowledge through the <see cref="KnowledgeSystem"/>.</summary>
public sealed class LearnEffect : Effect
{
    public Tag Knowledge { get; set; }

    public override void Apply(ConditionContext context)
    {
        KnowledgeSystem? knowledge = context.GetService<KnowledgeSystem>();
        knowledge?.Learn(Knowledge);
    }

    public override string Describe() => $"Learn {Knowledge}";
}
