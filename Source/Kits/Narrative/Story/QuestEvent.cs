namespace Straylight.Kits.Story;

/// <summary>One change of a quest this frame, in the kit's event list; the objective's place for <see cref="QuestEventType.ObjectiveDone"/>, else -1.</summary>
public struct QuestEvent
{
    public QuestEventType Type;
    public QuestDefinition? Quest;
    public int Objective;
}
