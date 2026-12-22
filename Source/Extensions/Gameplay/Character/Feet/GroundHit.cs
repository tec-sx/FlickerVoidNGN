using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Feet;

/// <summary>Where the ground was found under a foot, in the character's skeleton space; <see cref="Found"/> is false when nothing was.</summary>
public readonly struct GroundHit
{
    public readonly bool Found;

    public readonly Vector3 Point;

    public readonly Vector3 Normal;

    public GroundHit(bool found, Vector3 point, Vector3 normal)
    {
        Found = found;
        Point = point;
        Normal = normal;
    }
}
