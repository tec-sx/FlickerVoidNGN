using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Handling;

/// <summary>What one person has in hand and how it is put before them.</summary>
internal struct HeldThing
{
    public Entity Holder;
    public Entity Prop;
    public bool IsDragged;

    /// <summary>How far before the feet and over them its grip is carried, or how far from them it is dragged.</summary>
    public float Ahead;
    public float Height;

    /// <summary>In radians about the vertical: how it is turned from the way its holder looks.</summary>
    public float Spin;

    /// <summary>Where it would be put or thrown now.</summary>
    public bool IsAimed;
    public Vector3 Aim;

    /// <summary>Where it is being put, and seconds it may still take.</summary>
    public bool IsPut;
    public Vector3 Place;
    public Quaternion Turn;
    public float Left;
}
