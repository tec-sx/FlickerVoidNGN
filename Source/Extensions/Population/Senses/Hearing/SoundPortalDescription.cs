using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>A way sound takes from one room to another: a doorway, a window, a hatch, facing along its entity's Z.</summary>
public struct SoundPortalDescription
{
    /// <summary>Width and height.</summary>
    public Vector2 Size;

    /// <summary>How many metres longer the way counts through it while it is shut.</summary>
    public float ClosedLoss;

    /// <summary>How open it is, from 0 to 1, when it has no leaf.</summary>
    public float Open;

    /// <summary>The door in it, by whose turn it is open or shut; none for a way that is what <see cref="Open"/> says.</summary>
    public EntityId Leaf;
}
