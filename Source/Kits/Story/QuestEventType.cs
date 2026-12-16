namespace Straylight.Kits.Story;

/// <summary>What happened to a quest this frame.</summary>
public enum QuestEventType : byte
{
    Started,
    ObjectiveDone,
    Completed,
    Failed,
    Tracked,
}
