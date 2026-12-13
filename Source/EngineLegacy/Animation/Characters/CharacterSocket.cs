using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>A named place on a joint that things are hung from.</summary>
public sealed class CharacterSocket
{
    public string Joint { get; set; } = "";

    /// <summary>Where the socket sits from its joint, in metres along the joint's axes.</summary>
    public Vector3 Offset { get; set; }

    public Quaternion Rotation { get; set; } = Quaternion.Identity;
}
