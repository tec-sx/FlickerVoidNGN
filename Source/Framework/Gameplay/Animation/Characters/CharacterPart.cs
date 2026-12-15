using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>One part of a character: a skin, a mesh on a joint or a proxy, CRYENGINE's attachment.</summary>
public sealed class CharacterPart : IAnimationData
{
    public CharacterPartKind Kind;

    /// <summary>The mesh, for a skin or a joint part.</summary>
    public string Mesh = "";

    /// <summary>The joint a joint part or a proxy is on.</summary>
    public string Joint = "";

    /// <summary>The body regions a skin part cuts away beneath it, so skin never pokes through clothes.</summary>
    public List<string> Hides = new List<string>();

    /// <summary>Where a joint part or proxy sits from its joint, in metres along the joint's axes.</summary>
    public Vector3 Offset;

    /// <summary>How a joint part or proxy is turned from its joint.</summary>
    public Quaternion Rotation = Quaternion.Identity;

    /// <summary>A proxy's shape.</summary>
    public ProxyShape Shape;

    /// <summary>A proxy's radius, in metres.</summary>
    public float Radius = 0.1f;

    /// <summary>A capsule proxy's length between its two ends' centres, in metres.</summary>
    public float Length = 0.2f;

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Kind = reader.ReadEnum(data, "kind", Kind);
        Mesh = reader.ReadString(data, "mesh", Mesh);
        Joint = reader.ReadString(data, "joint", Joint);
        Hides = reader.ReadStringList(data, "hides", Hides);
        Offset = reader.ReadVector3(data, "offset", Offset);
        Rotation = reader.ReadQuaternion(data, "rotation", Rotation);
        Shape = reader.ReadEnum(data, "shape", Shape);
        Radius = reader.ReadFloat(data, "radius", Radius);
        Length = reader.ReadFloat(data, "length", Length);
    }
}
