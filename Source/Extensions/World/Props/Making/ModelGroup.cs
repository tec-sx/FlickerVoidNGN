using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Extensions.Props.Making;

/// <summary>What moves as one: the prop itself with every part fixed to it, a part on a joint with what is on it, or a piece of a broken one; its space is about its origin.</summary>
internal sealed class ModelGroup
{
    /// <summary>The part it moves by, by its number in the file; -1 for the prop itself and what broke off it.</summary>
    public int Part = -1;

    /// <summary>Where its space stands in the prop's: a moving one's pivot, a piece's middle.</summary>
    public Vector3 Origin;
    public Solid[] Solids = Array.Empty<Solid>();

    /// <summary>What it is drawn with, a run of triangles a look, and the looks by their numbers; null in a game that does not draw.</summary>
    public Mesh? Mesh;
    public int[] Slots = Array.Empty<int>();
    public ShapeHandle Shape = ShapeHandle.None;
    public Bounds Bounds = Bounds.Empty;
    public float Mass;

    /// <summary>Cubic metres of water it takes the place of; a hollow part's hollow with it.</summary>
    public float Volume;
    public int Matter;

    /// <summary>How far the middle of its mass is from its shape's own.</summary>
    public Vector3 CenterOffset;
}
