using System.Numerics;

using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>An entity a timeline hangs on a character's joint this frame, placed once the character is posed.</summary>
internal readonly struct TimelineAttachment
{
    public readonly Entity Item;

    public readonly Entity Carrier;

    public readonly string Socket;

    public readonly Vector3 Offset;

    public readonly Quaternion Rotation;

    public TimelineAttachment(Entity item, Entity carrier, string socket, Vector3 offset, Quaternion rotation)
    {
        Item = item;
        Carrier = carrier;
        Socket = socket;
        Offset = offset;
        Rotation = rotation;
    }
}
