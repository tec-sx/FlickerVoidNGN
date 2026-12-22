namespace Straylight.Kits.Dialogue;

/// <summary>What happened in a conversation this frame.</summary>
public enum DialogueEventType : byte
{
    Started,
    Line,
    Choices,
    Ended,
}
