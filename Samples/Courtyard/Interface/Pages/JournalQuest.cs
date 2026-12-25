using System.Collections.Generic;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>A quest in the journal: its name, where it stands, whether the player tracks it, and its objectives shown.</summary>
public sealed class JournalQuest
{
    public JournalQuest(string name, string state, bool isTracked, bool isOver, List<JournalObjective> objectives)
    {
        Name = name;
        State = state;
        IsTracked = isTracked;
        IsOver = isOver;
        Objectives = objectives;
    }

    public string Name { get; }

    public string State { get; }

    public bool IsTracked { get; }

    /// <summary>Completed or failed.</summary>
    public bool IsOver { get; }

    public List<JournalObjective> Objectives { get; }
}
