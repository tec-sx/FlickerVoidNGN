using System.Numerics;
using Straylight.Engine.Graphics.Materials;

namespace Straylight.Framework.Graphics.Volumes;

/// <summary>A decal: a box around its entity, turned with it, that shines a material's picture toward the entity's -Z onto what stands in it.</summary>
public struct DecalDescription
{
    /// <summary>What it shows, null for the default material.</summary>
    public Material? Material;

    /// <summary>Across the picture, up it and how deep it shines, centred on the entity and scaled with it.</summary>
    public Vector3 Size;

    /// <summary>How much of it there is, from 0 to 1.</summary>
    public float Opacity;

    /// <summary>A higher order lies on top; of two alike, the one added later does.</summary>
    public int Order;

    /// <summary>How many times the picture repeats across the box and up it.</summary>
    public Vector2 Tiling;

    /// <summary>Whether its picture's colours are times their alpha already, as a view's drawing is.</summary>
    public bool IsPremultiplied;

    public DecalDescription(Material? material, Vector3 size)
    {
        Material = material;
        Size = size;
        Opacity = 1;
        Order = 0;
        Tiling = Vector2.One;
        IsPremultiplied = false;
    }
}
