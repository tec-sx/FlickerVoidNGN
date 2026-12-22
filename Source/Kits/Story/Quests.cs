using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Story;

/// <summary>
/// The quests of the data read: starts them by their conditions or by effects, does their objectives and completes them as facts
/// change, fails them, and follows the one the player tracks. Every state lives in facts (a quest's id holds its state, an
/// objective's id is true once done, <c>Story.Tracked</c> names the tracked quest), so saves keep it all. Conditions are checked for
/// <see cref="Player"/>, which the game sets. It makes nothing each frame.
/// </summary>
public sealed class Quests
{
    public const string TrackedFact = "Story.Tracked";

    /// <summary>How often one evaluation goes over the quests while their effects keep changing each other.</summary>
    public const int MaxPasses = 8;

    private readonly Game _game;
    private readonly EventList<QuestEvent> _events;
    private readonly Tag _tracked;
    private bool _changed;
    private Entity _player;

    public Quests(Game game, EventList<QuestEvent> events)
    {
        _game = game;
        _events = events;
        _tracked = game.Tags.Declare(TrackedFact);
    }

    public EventList<QuestEvent> Events
    {
        get
        {
            return _events;
        }
    }

    /// <summary>Whom the quests' conditions are checked for and their effects applied to, as the instigator.</summary>
    public Entity Player
    {
        get
        {
            return _player;
        }

        set
        {
            if (_player != value)
            {
                _player = value;
                _game.RuleChanges.Move();
            }
        }
    }

    public ReadOnlySpan<QuestDefinition> All
    {
        get
        {
            return _game.Definitions.All<QuestDefinition>();
        }
    }

    /// <summary>The quest the player follows; null when none.</summary>
    public QuestDefinition? Tracked
    {
        get
        {
            Tag id = _game.Facts.Get(_tracked).AsTag;
            QuestDefinition? quest;
            if (id.IsNone || !_game.Definitions.TryGet<QuestDefinition>(id, out quest))
            {
                return null;
            }

            return quest;
        }
    }

    public QuestStateType GetState(QuestDefinition quest)
    {
        return (QuestStateType)_game.Facts.GetInt(quest.Id);
    }

    public bool IsDone(QuestObjective objective)
    {
        return _game.Facts.GetBool(objective.Id);
    }

    /// <summary>Whether the objective shows now: its quest goes on or ended, and its show conditions pass.</summary>
    public bool IsShown(QuestObjective objective)
    {
        if (objective.ShownWhen.Conditions.Length == 0)
        {
            return true;
        }

        RuleContext context = CreateContext();
        return objective.ShownWhen.Evaluate(in context);
    }

    /// <summary>Starts a quest that has not started, applies its start effects, and tracks it when none is tracked.</summary>
    public bool Start(QuestDefinition quest)
    {
        if (GetState(quest) != QuestStateType.NotStarted)
        {
            return false;
        }

        SetState(quest, QuestStateType.Active);
        Tell(QuestEventType.Started, quest, -1);
        if (Tracked is null)
        {
            Track(quest);
        }

        RuleContext context = CreateContext();
        quest.OnStarted.Apply(in context);
        return true;
    }

    public bool Complete(QuestDefinition quest)
    {
        return End(quest, QuestStateType.Completed);
    }

    public bool Fail(QuestDefinition quest)
    {
        return End(quest, QuestStateType.Failed);
    }

    /// <summary>Does an objective of a quest that goes on; false when the quest does not go on, has no such objective or did it before.</summary>
    public bool CompleteObjective(QuestDefinition quest, int objective)
    {
        if (objective < 0 || objective >= quest.Objectives.Length || GetState(quest) != QuestStateType.Active || IsDone(quest.Objectives[objective]))
        {
            return false;
        }

        _game.Facts.Set(quest.Objectives[objective].Id, FactValue.From(true));
        _changed = true;
        Tell(QuestEventType.ObjectiveDone, quest, objective);
        return true;
    }

    /// <summary>Finds the quest whose objective this is, and does it.</summary>
    public bool CompleteObjective(Tag objective)
    {
        ReadOnlySpan<QuestDefinition> quests = All;
        for (int i = 0; i < quests.Length; i++)
        {
            QuestObjective[] objectives = quests[i].Objectives;
            for (int o = 0; o < objectives.Length; o++)
            {
                if (objectives[o].Id == objective)
                {
                    return CompleteObjective(quests[i], o);
                }
            }
        }

        return false;
    }

    /// <summary>Makes the quest the one the player follows; null follows none.</summary>
    public void Track(QuestDefinition? quest)
    {
        Tag id = Tag.None;
        if (quest is not null)
        {
            id = quest.Id;
        }

        _game.Facts.Set(_tracked, FactValue.From(id));
        Tell(QuestEventType.Tracked, quest, -1);
    }

    /// <summary>
    /// Starts, fails and completes the quests and their objectives by their conditions; as their effects change facts, it goes over
    /// them again, at most <see cref="MaxPasses"/> times.
    /// </summary>
    public void Evaluate()
    {
        ReadOnlySpan<QuestDefinition> quests = All;
        for (int pass = 0; pass < MaxPasses; pass++)
        {
            _changed = false;
            RuleContext context = CreateContext();
            for (int i = 0; i < quests.Length; i++)
            {
                Evaluate(quests[i], in context);
            }

            if (!_changed)
            {
                return;
            }
        }
    }

    private void Evaluate(QuestDefinition quest, in RuleContext context)
    {
        QuestStateType state = GetState(quest);
        if (state == QuestStateType.NotStarted)
        {
            if (quest.StartWhen.Conditions.Length > 0 && quest.StartWhen.Evaluate(in context))
            {
                Start(quest);
            }

            return;
        }

        if (state != QuestStateType.Active)
        {
            return;
        }

        if (quest.FailWhen.Conditions.Length > 0 && quest.FailWhen.Evaluate(in context))
        {
            Fail(quest);
            return;
        }

        int done = 0;
        QuestObjective[] objectives = quest.Objectives;
        for (int i = 0; i < objectives.Length; i++)
        {
            QuestObjective objective = objectives[i];
            bool isDone = IsDone(objective);
            if (!isDone && objective.DoneWhen.Conditions.Length > 0 && IsShown(objective) && objective.DoneWhen.Evaluate(in context))
            {
                CompleteObjective(quest, i);
                isDone = true;
            }

            if (isDone && !objective.Optional)
            {
                done++;
            }
        }

        if (quest.Needed > 0 && done == quest.Needed)
        {
            Complete(quest);
        }
    }

    private bool End(QuestDefinition quest, QuestStateType state)
    {
        if (GetState(quest) != QuestStateType.Active)
        {
            return false;
        }

        SetState(quest, state);
        QuestEventType type = QuestEventType.Failed;
        EffectList effects = quest.OnFailed;
        if (state == QuestStateType.Completed)
        {
            type = QuestEventType.Completed;
            effects = quest.OnCompleted;
        }

        Tell(type, quest, -1);
        QuestDefinition? tracked = Tracked;
        if (tracked is not null && tracked.Id == quest.Id)
        {
            Track(FindActive());
        }

        RuleContext context = CreateContext();
        effects.Apply(in context);
        return true;
    }

    private QuestDefinition? FindActive()
    {
        ReadOnlySpan<QuestDefinition> quests = All;
        for (int i = 0; i < quests.Length; i++)
        {
            if (GetState(quests[i]) == QuestStateType.Active)
            {
                return quests[i];
            }
        }

        return null;
    }

    private void SetState(QuestDefinition quest, QuestStateType state)
    {
        _game.Facts.Set(quest.Id, FactValue.From((int)state));
        _changed = true;
    }

    private RuleContext CreateContext()
    {
        return _game.Flow.CreateContext(Player, Entity.None);
    }

    private void Tell(QuestEventType type, QuestDefinition? quest, int objective)
    {
        QuestEvent change = new QuestEvent();
        change.Type = type;
        change.Quest = quest;
        change.Objective = objective;
        _events.Add(in change);
    }
}
