using Straylight.Framework.Rules;

namespace Straylight.Kits.Story;

/// <summary>The condition <c>questIs</c>: the quest (<c>quest</c>) stands where <c>state</c> says (<c>notStarted</c>, <c>active</c>, <c>completed</c>, <c>failed</c>).</summary>
public sealed class QuestIsCondition : Condition
{
    public Tag Id;
    public QuestStateType State;

    private readonly Quests _quests;
    private readonly DefinitionLibrary _definitions;

    public QuestIsCondition(Quests quests, DefinitionLibrary definitions)
    {
        _quests = quests;
        _definitions = definitions;
    }

    public override bool Evaluate(in RuleContext context)
    {
        QuestDefinition? quest;
        if (!_definitions.TryGet<QuestDefinition>(Id, out quest))
        {
            return State == QuestStateType.NotStarted;
        }

        return _quests.GetState(quest!) == State;
    }
}
