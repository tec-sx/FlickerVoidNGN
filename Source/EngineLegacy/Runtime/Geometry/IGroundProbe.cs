using System.Numerics;

using Arch.Core;

namespace FlickerVoid.EngineLegacy.Runtime.Geometry;

/// <summary>Finds the ground along a ray for what stands on it without a body of its own, such as a character's feet; physics gives it.</summary>
public interface IGroundProbe
{
    /// <summary>The nearest surface along the ray within <paramref name="maxDistance"/> other than the ignored entity's body: where it was met and the way it faces.</summary>
    bool FindGround(Ray ray, float maxDistance, Entity ignored, out Vector3 point, out Vector3 normal);
}
