using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Framework.Gameplay.Physics.Tests.Shapes;

/// <summary>The shapes of a physics world with a floor, and dynamic bodies made of them.</summary>
public sealed class ShapeTableTestsBuilder : IDisposable
{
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

    public void Dispose()
    {
        World.Dispose();
    }
}
