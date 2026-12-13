using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>A place a procedural node reaches or looks at, in the character's skeleton space, with how much it counts.</summary>
public readonly record struct RigTarget(Vector3 Position, Quaternion Rotation, bool HasRotation, float Weight);
