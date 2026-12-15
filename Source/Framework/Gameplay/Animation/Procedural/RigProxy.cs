using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Characters;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>A proxy found on a skeleton: the joint it rides, its place from the joint, and its shape.</summary>
public sealed class RigProxy
{
    public readonly string Name;

    public readonly int Joint;

    public readonly Vector3 Offset;

    public readonly Quaternion Rotation;

    public readonly ProxyShape Shape;

    public readonly float Radius;

    public readonly float Length;

    public RigProxy(string name, int joint, Vector3 offset, Quaternion rotation, ProxyShape shape, float radius, float length)
    {
        Name = name;
        Joint = joint;
        Offset = offset;
        Rotation = rotation;
        Shape = shape;
        Radius = radius;
        Length = length;
    }
}
