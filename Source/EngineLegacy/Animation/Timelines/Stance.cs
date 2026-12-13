using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>
/// Where a character stands to reach a point: its origin's place on the ground, its facing toward the point, the point it reaches
/// (at the height that suits it) and the metres its limb falls short of it at full stretch.
/// </summary>
public readonly record struct Stance(Vector3 Position, Quaternion Rotation, Vector3 Reach, float Short);
