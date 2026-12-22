using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Physics.Triggers;

/// <summary>
/// Two bodies began or stopped touching. A beginning carries the first point, the normal from A to B and the speed at which they
/// met along it; an end carries only the two. A pair that touches in several places at once begins and ends once.
/// </summary>
public readonly struct ContactEvent
{
    public readonly Entity A;
    public readonly Entity B;
    public readonly Vector3 Point;
    public readonly Vector3 Normal;
    public readonly float Speed;
    public readonly bool Began;

    public ContactEvent(Entity a, Entity b, Vector3 point, Vector3 normal, float speed, bool began)
    {
        A = a;
        B = b;
        Point = point;
        Normal = normal;
        Speed = speed;
        Began = began;
    }
}
