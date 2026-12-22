namespace Straylight.Kits.Story;

/// <summary>Where a quest stands; its number is kept in the fact its id names, so saves keep it.</summary>
public enum QuestStateType : byte
{
    NotStarted,
    Active,
    Completed,
    Failed,
}
