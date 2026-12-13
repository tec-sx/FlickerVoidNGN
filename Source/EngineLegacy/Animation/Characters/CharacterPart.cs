using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>One part of a character: a skin, a mesh on a joint or a proxy, CRYENGINE's attachment.</summary>
public sealed class CharacterPart
{
    public CharacterPartKind Kind { get; set; }

    /// <summary>The mesh, for a skin or a joint part.</summary>
    [ContentFile(".glb", ".gltf")]
    public string Mesh { get; set; } = "";

    /// <summary>The joint a joint part or a proxy is on.</summary>
    public string Joint { get; set; } = "";

    /// <summary>The body regions a skin part cuts away beneath it, so skin never pokes through clothes.</summary>
    public List<string> Hides { get; set; } = [];

    /// <summary>Where a joint part or proxy sits from its joint, in metres along the joint's axes.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>How a joint part or proxy is turned from its joint.</summary>
    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    /// <summary>A proxy's shape.</summary>
    public ProxyShape Shape { get; set; }

    /// <summary>A proxy's radius, in metres.</summary>
    public float Radius { get; set; } = 0.1f;

    /// <summary>A capsule proxy's length between its two ends' centres, in metres.</summary>
    public float Length { get; set; } = 0.2f;
}
