using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Frames;

/// <summary>Flat ground at a height, facing up, which keeps the rays cast at it and the entities they ignored.</summary>
internal sealed class FlatGround(float height) : IGroundProbe
{
    public List<(Ray Ray, float MaxDistance, Entity Ignored)> Casts { get; } = [];

    public bool FindGround(Ray ray, float maxDistance, Entity ignored, out Vector3 point, out Vector3 normal)
    {
        Casts.Add((ray, maxDistance, ignored));
        point = default;
        normal = Vector3.UnitY;
        if (ray.Direction.Y >= 0)
        {
            return false;
        }

        float distance = (ray.Origin.Y - height) / -ray.Direction.Y;
        if (distance < 0 || distance > maxDistance)
        {
            return false;
        }

        point = ray.GetPoint(distance);
        return true;
    }
}
