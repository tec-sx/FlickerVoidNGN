using System.Numerics;

namespace Straylight.Framework.Entities;

/// <summary>A place: position, rotation and scale, 40 bytes of plain data.</summary>
public struct Transform
{
    public static readonly Transform Identity = CreateIdentity();

    public Vector3 Position;
    public Quaternion Rotation;
    public Vector3 Scale;

    private static Transform CreateIdentity()
    {
        Transform identity = new Transform();
        identity.Rotation = Quaternion.Identity;
        identity.Scale = Vector3.One;
        return identity;
    }
}
