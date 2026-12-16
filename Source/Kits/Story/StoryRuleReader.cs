using System.Text.Json;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Story;

/// <summary>Reads the kit's conditions and effects by their names.</summary>
internal sealed class StoryRuleReader
{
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

    private Condition ReadQuestIs(JsonElement data)
    {
        QuestIsCondition condition = new QuestIsCondition(_quests, _definitions);
        condition.Id = ReadTag(data, "quest"u8);
        condition.State = ReadState(data);
        JsonElement text;
        if (data.TryGetProperty("failureText"u8, out text))
        {
            condition.FailureText = LocalizedText.Read(text);
        }

        return condition;
    }

    private Effect ReadStart(JsonElement data)
    {
        return ReadEffect(data, QuestRuleType.Start, "quest"u8);
    }

    private Effect ReadComplete(JsonElement data)
    {
        return ReadEffect(data, QuestRuleType.Complete, "quest"u8);
    }

    private Effect ReadFail(JsonElement data)
    {
        return ReadEffect(data, QuestRuleType.Fail, "quest"u8);
    }

    private Effect ReadTrack(JsonElement data)
    {
        return ReadEffect(data, QuestRuleType.Track, "quest"u8);
    }

    private Effect ReadCompleteObjective(JsonElement data)
    {
        return ReadEffect(data, QuestRuleType.CompleteObjective, "objective"u8);
    }

    private QuestEffect ReadEffect(JsonElement data, QuestRuleType type, System.ReadOnlySpan<byte> key)
    {
        QuestEffect effect = new QuestEffect(_quests, _definitions);
        effect.Type = type;
        effect.Id = ReadTag(data, key);
        return effect;
    }

    private Tag ReadTag(JsonElement data, System.ReadOnlySpan<byte> key)
    {
        JsonElement value;
        if (!data.TryGetProperty(key, out value) || value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException("A quest rule names no " + System.Text.Encoding.UTF8.GetString(key) + ".");
        }

        string name = value.GetString() ?? string.Empty;
        return _tags.Get(name);
    }

    private static QuestStateType ReadState(JsonElement data)
    {
        JsonElement value;
        if (!data.TryGetProperty("state"u8, out value))
        {
            return QuestStateType.Active;
        }

        string? name = value.GetString();
        if (name == "notStarted")
        {
            return QuestStateType.NotStarted;
        }

        if (name == "completed")
        {
            return QuestStateType.Completed;
        }

        if (name == "failed")
        {
            return QuestStateType.Failed;
        }

        if (name == "active")
        {
            return QuestStateType.Active;
        }

        throw new JsonException("A questIs condition's state is notStarted, active, completed or failed, not '" + name + "'.");
    }
}
