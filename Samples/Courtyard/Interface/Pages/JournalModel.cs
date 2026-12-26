using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;
using Straylight.Kits.Story;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The quests panel of the MAP page: the quests started, those going on first and the tracked one at the top, each with its objectives
/// shown, done ones struck. Made again as the page shows.
/// </summary>
public sealed partial class JournalModel : ViewModel
{
    private readonly Kits.Story.Quests _quests;
    private List<JournalQuest> _entries = new List<JournalQuest>();

    public JournalModel(Kits.Story.Quests quests)
    {
        _quests = quests;
    }

    public List<JournalQuest> Entries
    {
        get
        {
            return _entries;
        }
    }

    public void Fill()
    {
        _entries = new List<JournalQuest>();
        QuestDefinition? tracked = _quests.Tracked;
        if (tracked is not null)
        {
            Add(tracked);
        }

        Add(tracked, QuestStateType.Active);
        Add(tracked, QuestStateType.Completed);
        Add(tracked, QuestStateType.Failed);
        Changed();
    }

    private void Add(QuestDefinition? tracked, QuestStateType state)
    {
        ReadOnlySpan<QuestDefinition> all = _quests.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != tracked && _quests.GetState(all[i]) == state)
            {
                Add(all[i]);
            }
        }
    }

    private void Add(QuestDefinition quest)
    {
        List<JournalObjective> objectives = new List<JournalObjective>();
        for (int i = 0; i < quest.Objectives.Length; i++)
        {
            QuestObjective objective = quest.Objectives[i];
            if (_quests.IsShown(objective))
            {
                bool isDone = _quests.IsDone(objective);
                objectives.Add(new JournalObjective(objective.Text, isDone, objective.Optional));
            }
        }

        LocalizedText word = CourtyardTexts.Active;
        QuestStateType state = _quests.GetState(quest);
        if (state == QuestStateType.Completed)
        {
            word = CourtyardTexts.Completed;
        }
        else if (state == QuestStateType.Failed)
        {
            word = CourtyardTexts.Failed;
        }

        _entries.Add(new JournalQuest(quest.Name, word, state != QuestStateType.Active, objectives));
    }
}
