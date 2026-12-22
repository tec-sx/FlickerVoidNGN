using Straylight.Framework;
using Straylight.Framework.Events;

namespace Straylight.Kits.Story;

/// <summary>
/// The story kit, a module a game lists: the data <c>quest</c> (<c>.slquest</c> files) with their objectives; the condition
/// <c>questIs</c>; the effects <c>startQuest</c>, <c>completeQuest</c>, <c>failQuest</c>, <c>trackQuest</c> and
/// <c>completeObjective</c>; and the event list of <see cref="QuestEvent"/>. A quest's state, its objectives and the tracked quest
/// are facts, so saves keep them. The interface shows them from <see cref="Quests"/>; this kit draws nothing.
/// </summary>
public sealed class StoryKit : GameModule
{
    public const string QuestExtension = ".slquest";

    private Quests? _quests;
    private StorySystem? _system;
    private StoryEventsSystem? _events;

    public override string Name
    {
        get
        {
            return "Story";
        }
    }

    public Quests Quests
    {
        get
        {
            return _quests!;
        }
    }

    public override void Load(Game game)
    {
        StoryJson json = new StoryJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("quest", json.QuestDefinition, QuestExtension);
        game.Tags.Declare("Quest");
        EventList<QuestEvent> events = game.Events.Declare<QuestEvent>(this);
        _quests = new Quests(game, events);
        StoryRuleReader reader = new StoryRuleReader(_quests, game.Definitions, game.Tags);
        reader.Register(game.Rules);
        _events = new StoryEventsSystem(_quests);
        game.Frame.Add(FramePhaseType.Logic, _events, StoryEventsSystem.Order);
        _system = new StorySystem(_quests, game);
        game.Frame.Add(FramePhaseType.Logic, _system, StorySystem.Order);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        if (_events is not null)
        {
            game.Frame.Remove(_events);
        }
    }
}
