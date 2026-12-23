using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>One body of water: what its scene says, where it stands, what was baked of it, and what was made to show and hear it.</summary>
internal sealed class WaterBody
{
    public readonly Entity Entity;
    public WaterShape Shape;
    public readonly WaterBakeJob Job = new WaterBakeJob();

    public WaterLook Look;
    public WaterWaves Waves;

    /// <summary>The place its entity stood at when it was laid out; none while it is inactive, and then it is no water at all.</summary>
    public Matrix4x4 Place;

    /// <summary>The still surface's height; a river's is its last point's, and its surface climbs from there.</summary>
    public float Level;

    /// <summary>What <see cref="WaterTable.SetLevel"/> added to the height its entity gives it.</summary>
    public float Raised;

    /// <summary>Whether what its scene says of it changed since it was laid out, and whether its bed is cut into the Terrain.</summary>
    public bool IsChanged;
    public bool IsCut;

    /// <summary>A river's course, or a lake's and the sea's grid, as <see cref="Bed"/> was baked of it.</summary>
    public RiverCourse? Course;
    public WaterGrid? Grid;

    /// <summary>Those it is laid out in, which its next bake takes.</summary>
    public RiverCourse? NextCourse;
    public WaterGrid? NextGrid;

    /// <summary>What is known of its water; none until it was baked once.</summary>
    public WaterBed? Bed;

    /// <summary>The box its ground is looked at in, and the box everything it draws lies in.</summary>
    public Bounds Box;

    /// <summary>The share of its waves the wind raises.</summary>
    public float Share = 1;

    /// <summary>Whether its ground changed since its bake began, and the seconds it still waits for the ground to rest.</summary>
    public bool IsStale;
    public float Quiet;

    /// <summary>The physics step whose changes of surfaces its last bake had seen already.</summary>
    public int SeenStep;

    /// <summary>Its row among the surfaces the renderer draws, or -1.</summary>
    public int SurfaceRow = -1;
    public Mesh? Mesh;
    public Texture? Map;

    /// <summary>The entities its sound and its mist are on; none without them.</summary>
    public Entity Voice = Entity.None;
    public Entity Mist = Entity.None;

    public WaterBody(Entity entity, WaterShape shape, WaterLook look)
    {
        Entity = entity;
        Shape = shape;
        Look = look;
    }

    public bool IsPresent
    {
        get
        {
            return Place != default;
        }
    }

    /// <summary>The highest its waves reach over the level, whichever way they fall together.</summary>
    public float Reach
    {
        get
        {
            return Shape.Type == WaterShapeType.River ? 0.5f : Look.Height * 2;
        }
    }
}
