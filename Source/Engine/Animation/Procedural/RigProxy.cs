using System.Numerics;

using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Engine.Animation.Procedural;

/// <summary>A proxy found on a skeleton: the joint it rides, its place from the joint, and its shape.</summary>
public sealed record RigProxy(string Name, int Joint, Vector3 Offset, Quaternion Rotation, ProxyShape Shape, float Radius, float Length);
