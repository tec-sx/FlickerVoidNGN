using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Sockets;

/// <summary>
/// Hangs the entity on a joint of a character, such as a lantern in a hand: each frame the character is posed, the entity is put
/// where the joint is and turned as it is, moved by an offset in the joint's space; its own scale is kept.
/// </summary>
public struct SocketAttachment
{
    public SocketAttachment()
    {
    }

    /// <summary>The character, by its name; empty for the entity this one is nested under.</summary>
    [EntityReference]
    public string Target { get; set; } = "";

    /// <summary>The joint's name in the character's skeleton, such as <c>hand_r</c>.</summary>
    public string Socket { get; set; } = "";

    /// <summary>Where the entity sits from the joint, in metres along the joint's axes.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>How the entity is turned from the joint.</summary>
    public Quaternion Rotation { get; set; } = Quaternion.Identity;
}
