namespace Straylight.Kits.Dialogue;

/// <summary>A row of the <c>dialogue</c> kind: who the entity speaks as, and its conversation's flow graph (empty: it only speaks in others').</summary>
public struct Participant
{
    public SpeakerDefinition? Speaker;
    public string Conversation;
}
