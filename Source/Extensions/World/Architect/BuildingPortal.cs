using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Architect;

/// <summary>A way sound takes through a building's wall or floor: an opening of a wall, a hole or a stair's in a floor, facing along its entity's Z.</summary>
public struct BuildingPortal
{
    public Entity Portal;
    public Entity Building;

    /// <summary>Width and height.</summary>
    public Vector2 Size;

    /// <summary>How many metres longer the way counts through it while it is shut; 0 for one that is never shut.</summary>
    public float ClosedLoss;

    /// <summary>The door's first leaf, by whose turn it is open; none for a window or a way that is open.</summary>
    public Entity Leaf;
}
