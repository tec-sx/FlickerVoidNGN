using System;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Story;

/// <summary>Reads the kit's conditions and effects by their names.</summary>
internal sealed class StoryRuleReader
{
    private static readonly string[] StateNames = new string[] { "notStarted", "active", "completed", "failed" };

    private readonly Quests _quests;
    private readonly DefinitionLibrary _definitions;
    private readonly TagRegistry _tags;

    public StoryRuleReader(Quests quests, DefinitionLibrary definitions, TagRegistry tags)
    {
        _quests = quests;
        _definitions = definitions;
        _tags = tags;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition("questIs", ReadQuestIs);
        rules.RegisterEffect("startQuest", ReadStart);
        rules.RegisterEffect("completeQuest", ReadComplete);
        rules.RegisterEffect("failQuest", ReadFail);
        rules.RegisterEffect("trackQuest", ReadTrack);
        rules.RegisterEffect("completeObjective", ReadCompleteObjective);
    }

    private Condition ReadQuestIs(FieldReader fields)
    {
        QuestIsCondition condition = new QuestIsCondition(_quests, _definitions);
        condition.Id = ReadTag(fields, "quest"u8);
        condition.State = (QuestStateType)fields.Word("state"u8, StateNames, (int)QuestStateType.Active);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Effect ReadStart(FieldReader fields)
    {
        return ReadEffect(fields, QuestRuleType.Start, "quest"u8);
    }

    private Effect ReadComplete(FieldReader fields)
    {
        return ReadEffect(fields, QuestRuleType.Complete, "quest"u8);
    }

    private Effect ReadFail(FieldReader fields)
    {
        return ReadEffect(fields, QuestRuleType.Fail, "quest"u8);
    }

    private Effect ReadTrack(FieldReader fields)
    {
        return ReadEffect(fields, QuestRuleType.Track, "quest"u8);
    }

    private Effect ReadCompleteObjective(FieldReader fields)
    {
        return ReadEffect(fields, QuestRuleType.CompleteObjective, "objective"u8);
    }

    private QuestEffect ReadEffect(FieldReader fields, QuestRuleType type, ReadOnlySpan<byte> key)
    {
        QuestEffect effect = new QuestEffect(_quests, _definitions);
        effect.Type = type;
        effect.Id = ReadTag(fields, key);
        return effect;
    }

    private Tag ReadTag(FieldReader fields, ReadOnlySpan<byte> key)
    {
        Tag tag = fields.KnownTag(key, _tags);
        if (tag.IsNone)
        {
            fields.Tell(key, "is left out.");
        }

        return tag;
    }
}
