namespace Straylight.Kits.Interaction;

/// <summary>What happened to an interactor: its focus came or went, it was asked to do something out of its reach, it began, it did it, or it stopped.</summary>
public enum InteractionEventType : byte
{
    Focused,
    Unfocused,
    Approach,
    Started,
    Succeeded,
    Ended,
}
