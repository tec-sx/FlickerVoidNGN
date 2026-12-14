using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>Where the ground was found under a foot, in the character's skeleton space; <see cref="Found"/> is false when nothing was.</summary>
public readonly record struct GroundHit(bool Found, Vector3 Point, Vector3 Normal);
