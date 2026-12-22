using Straylight.Framework.Entities;

namespace Straylight.Kits.Dialogue;

/// <summary>One change of the conversation this frame, in the kit's event list, with whose conversation it is.</summary>
public struct DialogueEvent
{
    public DialogueEventType Type;
    public Entity Owner;
}
