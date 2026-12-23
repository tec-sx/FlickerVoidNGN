using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>A portal as the graph keeps it: the rooms on its two sides, its leaf's place when shut, and its distance in the search going on.</summary>
internal struct SoundPortal
{
    public SoundPortalDescription Description;

    /// <summary>Its opening was set by the game, so saves keep it.</summary>
    public bool WasSet;
    public Vector3 Place;
    public Entity RoomA;
    public Entity RoomB;
    public Entity Leaf;
    public Vector3 LeafPlace;
    public Quaternion LeafRotation;
    public float Loss;
    public float Distance;
    public bool IsDone;
}
