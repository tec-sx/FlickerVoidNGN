using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Framework.Physics.Tests.Shapes;

/// <summary>The shapes of a physics world with a floor, and dynamic bodies made of them.</summary>
public sealed class ShapeTableTestsBuilder : IDisposable
{
    /// <summary>An area that holds every shape of the tests.</summary>
    public static readonly Bounds Everywhere = new Bounds(new Vector3(-1000), new Vector3(1000));

    public ShapeTableTestsBuilder()
    {
        World = new PhysicsManagerTestsBuilder();
    }

    public PhysicsManagerTestsBuilder World { get; }

    public ShapeTable Build()
    {
        World.Build();
        World.Floor();
        ShapeTable shapes = World.Physics.Shapes;
        shapes.Release(World.Physics.GetShape(World.FloorEntity));
        return shapes;
    }

    public Entity AddBody(ShapeHandle shape, Vector3 position)
    {
        Entity entity = World.Place(position);
        World.Physics.AddBody(entity, BodyDescription.Of(BodyKindType.Dynamic, shape));
        return entity;
    }

    /// <summary>Rolling heights within 3 m, a sample every cell.</summary>
    public static float[] Hills(int side, float cell)
    {
        float[] heights = new float[side * side];
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                heights[z * side + x] = 2 * MathF.Sin(x * cell * 0.4f) + MathF.Cos(z * cell * 0.7f);
            }
        }

        return heights;
    }

    public Entity AddGround(ShapeHandle field, Vector3 position)
    {
        Entity entity = World.Place(position);
        World.Physics.AddBody(entity, BodyDescription.Of(BodyKindType.Static, field));
        return entity;
    }

    /// <summary>Whether a ray straight down meets something above the floor.</summary>
    public bool HitsGround(Vector2 at)
    {
        Ray down = new Ray(new Vector3(at.X, 100, at.Y), -Vector3.UnitY);
        RayHit hit;
        return World.Physics.Raycast(in down, 200, LayerMask.All, out hit) && hit.Point.Y > 1;
    }

    public void Dispose()
    {
        World.Dispose();
    }
}
