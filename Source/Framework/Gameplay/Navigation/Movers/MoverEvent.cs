using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Navigation.Movers;

/// <summary>A mover arrived, finished turning or could not go on, and where: where it stands, or where it could not go.</summary>
public readonly struct MoverEvent
{
    public readonly Entity Entity;
    public readonly Vector3 Point;

    public MoverEvent(Entity entity, Vector3 point)
    {
        Entity = entity;
        Point = point;
    }
}
