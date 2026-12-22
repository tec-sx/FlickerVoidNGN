using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Extensions.Gameplay.Character.Stances;

/// <summary>
/// Where a character stands to reach a point: its origin's place on the ground, its facing toward the point, the point it reaches
/// (at the height that suits it) and the metres its limb falls short of it at full stretch.
/// </summary>
public readonly struct Stance
{
    public readonly Vector3 Position;

    public readonly Quaternion Rotation;

    public readonly Vector3 Reach;

    public readonly float Short;

    public Stance(Vector3 position, Quaternion rotation, Vector3 reach, float shortBy)
    {
        Position = position;
        Rotation = rotation;
        Reach = reach;
        Short = shortBy;
    }
}
