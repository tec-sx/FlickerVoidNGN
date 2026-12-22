using Straylight.Framework.Rules;

namespace Straylight.Kits.Story;

/// <summary>
/// The kit's effects: <c>startQuest</c>, <c>completeQuest</c>, <c>failQuest</c> and <c>trackQuest</c> (<c>quest</c>), and
/// <c>completeObjective</c> (<c>objective</c>). The quest is found as the effect applies, so a quest's file may name one read after it.
/// </summary>
public sealed class QuestEffect : Effect
{
    public QuestRuleType Type;
    public Tag Id;

    private readonly Quests _quests;
    private readonly DefinitionLibrary _definitions;

    public QuestEffect(Quests quests, DefinitionLibrary definitions)
    {
        _quests = quests;
        _definitions = definitions;
    }

    public override void Apply(in RuleContext context)
    {
        if (Type == QuestRuleType.CompleteObjective)
        {
            _quests.CompleteObjective(Id);
            return;
        }

        QuestDefinition? quest;
        if (!_definitions.TryGet<QuestDefinition>(Id, out quest))
        {
            return;
        }

        if (Type == QuestRuleType.Start)
        {
            _quests.Start(quest!);
        }
        else if (Type == QuestRuleType.Complete)
        {
            _quests.Complete(quest!);
        }
        else if (Type == QuestRuleType.Fail)
        {
            _quests.Fail(quest!);
        }
        else
        {
            _quests.Track(quest);
        }
    }
}
