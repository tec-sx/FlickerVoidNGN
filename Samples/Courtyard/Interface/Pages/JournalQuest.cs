using System.Collections.Generic;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A quest in the journal: its name, where it stands and its objectives shown.</summary>
public sealed partial class JournalQuest : ViewModel
{
    public readonly LocalizedText Name;
    public readonly LocalizedText State;

    /// <summary>Completed or failed.</summary>
    public readonly bool IsOver;
    public readonly List<JournalObjective> Objectives;

    public JournalQuest(LocalizedText name, LocalizedText state, bool isOver, List<JournalObjective> objectives)
    {
        Name = name;
        State = state;
        IsOver = isOver;
        Objectives = objectives;
    }
}
