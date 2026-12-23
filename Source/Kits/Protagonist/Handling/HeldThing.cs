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

    /// <summary>Where it is being put, and seconds it may still take.</summary>
    public bool IsPut;
    public Vector3 Place;
    public Quaternion Turn;
    public float Left;
}
