namespace Straylight.Framework.Saves;

/// <summary>Something that happened to a save, by its slot.</summary>
public readonly struct SaveEvent
{
    public readonly SaveEventType Type;
    public readonly string Slot;

    public SaveEvent(SaveEventType type, string slot)
    {
        Type = type;
        Slot = slot;
    }
}
