using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Holding;

/// <summary>One prop in somebody's hands.</summary>
internal struct Hold
{
    public Entity Holder;
    public Entity Prop;
    public HoldDescription Description;
    public Vector3 Position;
    public Quaternion Rotation;
    public bool HasTarget;

    /// <summary>Seconds it has been farther from its target than its slack.</summary>
    public float Far;

    /// <summary>In metres: how far that was the last time.</summary>
    public float Distance;

    /// <summary>It has the sound of its dragging, which plays.</summary>
    public bool HasScrape;
    public bool IsHeard;
}
