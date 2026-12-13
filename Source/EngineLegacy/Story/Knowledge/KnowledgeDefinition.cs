using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Definitions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Story.Knowledge;

/// <summary>A piece of knowledge; its id is the fact set to 1 when it is learned (Knowledge.Clue.BloodOnCoat).</summary>
public sealed class KnowledgeDefinition : Definition
{
    public KnowledgeKind Kind { get; set; } = KnowledgeKind.Clue;

    /// <summary>The ids of the knowledge that must be known before this can be learned.</summary>
    public List<Tag> Prerequisites { get; set; } = [];

    public EffectList OnLearned { get; set; } = new();
}
