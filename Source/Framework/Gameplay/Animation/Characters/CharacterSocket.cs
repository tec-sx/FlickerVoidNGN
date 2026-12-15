using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>A named place on a joint that things are hung from.</summary>
public sealed class CharacterSocket : IAnimationData
{
    public string Joint = "";

    /// <summary>Where the socket sits from its joint, in metres along the joint's axes.</summary>
    public Vector3 Offset;

    public Quaternion Rotation = Quaternion.Identity;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Joint = reader.ReadString(data, "joint", Joint);
        Offset = reader.ReadVector3(data, "offset", Offset);
        Rotation = reader.ReadQuaternion(data, "rotation", Rotation);
    }
}
