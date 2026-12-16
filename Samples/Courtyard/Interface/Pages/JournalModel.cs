using System;
using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Framework.Texts;
using Straylight.Kits.Interface;
using Straylight.Kits.Story;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>
/// The quests panel of the MAP page: the quests started, those going on first and the tracked one at the top, each with its objectives
/// shown, done ones struck. Made again as the page shows.
/// </summary>
public sealed class JournalModel : Model
{
    private static readonly PropertyChangedEventArgs EntriesChanged = new PropertyChangedEventArgs(nameof(Entries));
    private static readonly PropertyChangedEventArgs HasEntriesChanged = new PropertyChangedEventArgs(nameof(HasEntries));

    private readonly Kits.Story.Quests _quests;
    private readonly TextManager _texts;
    private List<JournalQuest> _shown = new List<JournalQuest>();

    public JournalModel(Kits.Story.Quests quests, TextManager texts)
    {
        _quests = quests;
        _texts = texts;
        Label = texts.Get(in CourtyardTexts.Quests);
    }

    public string Label { get; }

    public List<JournalQuest> Entries
    {
        get
        {
            return _shown;
        }
    }

    public bool HasEntries
    {
        get
        {
            return _shown.Count > 0;
        }
    }

    public void Fill()
    {
        List<JournalQuest> shown = new List<JournalQuest>();
        QuestDefinition? tracked = _quests.Tracked;
        if (tracked is not null)
        {
            shown.Add(Make(tracked, true));
        }

        Add(shown, tracked, QuestStateType.Active);
        Add(shown, tracked, QuestStateType.Completed);
        Add(shown, tracked, QuestStateType.Failed);
        _shown = shown;
        Notify(EntriesChanged);
        Notify(HasEntriesChanged);
    }

    private void Add(List<JournalQuest> shown, QuestDefinition? tracked, QuestStateType state)
    {
        ReadOnlySpan<QuestDefinition> all = _quests.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (ReferenceEquals(all[i], tracked) || _quests.GetState(all[i]) != state)
            {
                continue;
            }

            shown.Add(Make(all[i], false));
        }
    }

    private JournalQuest Make(QuestDefinition quest, bool isTracked)
    {
        List<JournalObjective> objectives = new List<JournalObjective>();
        for (int i = 0; i < quest.Objectives.Length; i++)
        {
            QuestObjective objective = quest.Objectives[i];
            if (!_quests.IsShown(objective))
            {
                continue;
            }

            string text = _texts.Get(in objective.Text);
            objectives.Add(new JournalObjective(text, _quests.IsDone(objective), objective.Optional));
        }

        QuestStateType state = _quests.GetState(quest);
        string stateText = _texts.Get(in CourtyardTexts.Active);
        if (state == QuestStateType.Completed)
        {
            stateText = _texts.Get(in CourtyardTexts.Completed);
        }
        else if (state == QuestStateType.Failed)
        {
            stateText = _texts.Get(in CourtyardTexts.Failed);
        }

        bool isOver = state == QuestStateType.Completed || state == QuestStateType.Failed;
        string name = _texts.Get(in quest.Name);
        return new JournalQuest(name, stateText, isTracked, isOver, objectives);
    }
}
