using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Physics.Tests.Shapes;

public sealed class ShapeTableTests : IDisposable
{
    private readonly ShapeTableTestsBuilder _builder = new ShapeTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AShapeKeepsItsKindAndSize()
    {
        ShapeTable shapes = _builder.Build();

        ShapeHandle box = shapes.AddBox(new Vector3(1, 2, 3));
        ShapeHandle ball = shapes.AddSphere(0.5f);
        ShapeHandle capsule = shapes.AddCapsule(0.3f, 1.8f);

        shapes.GetKind(box).Should().Be(ShapeKindType.Box);
        shapes.GetSize(box).Should().Be(new Vector3(1, 2, 3));
        shapes.GetKind(ball).Should().Be(ShapeKindType.Sphere);
        shapes.GetSize(ball).X.Should().Be(0.5f);
        shapes.GetKind(capsule).Should().Be(ShapeKindType.Capsule);
        shapes.GetSize(capsule).Should().Be(new Vector3(0.3f, 1.8f, 0));
        shapes.Count.Should().Be(4, "the floor keeps its own");
    }

    [Fact]
    public void ACapsuleNoTallerThanItsWidthIsASphere()
    {
        ShapeTable shapes = _builder.Build();

        ShapeHandle squat = shapes.AddCapsule(0.5f, 0.8f);

        shapes.GetKind(squat).Should().Be(ShapeKindType.Sphere);
        shapes.GetSize(squat).X.Should().Be(0.5f);
    }

    [Fact]
    public void ASizeOfNothingIsRefused()
    {
        ShapeTable shapes = _builder.Build();

        Action flat = () => shapes.AddBox(new Vector3(1, 0, 1));
        Action point = () => shapes.AddSphere(0);

        flat.Should().Throw<ArgumentOutOfRangeException>();
        point.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void AHullNeedsFourPoints()
    {
        ShapeTable shapes = _builder.Build();
        Vector3[] three = new Vector3[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitZ };
        Vector3[] four = new Vector3[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY };

        Action flat = () => shapes.AddHull(three);
        ShapeHandle hull = shapes.AddHull(four);

        flat.Should().Throw<ArgumentException>();
        shapes.GetKind(hull).Should().Be(ShapeKindType.Hull);
    }

    [Fact]
    public void AReleasedShapeGoesWithTheLastBodyMadeWithIt()
    {
        ShapeTable shapes = _builder.Build();
        ShapeHandle box = shapes.AddBox(new Vector3(0.5f));
        Entity crate = _builder.AddBody(box, new Vector3(0, 3, 0));

        shapes.Release(box);
        _builder.World.Run(2);

        shapes.Contains(box).Should().BeTrue();
        _builder.World.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(0.5f, 0.025f);

        _builder.World.Physics.RemoveBody(crate);

        shapes.Contains(box).Should().BeFalse();
        shapes.Count.Should().Be(1);
    }

    [Fact]
    public void TrianglesHoldABoxDroppedOnThem()
    {
        ShapeTable shapes = _builder.Build();
        Vector3[] points = new Vector3[] { new Vector3(-5, 0, -5), new Vector3(5, 0, -5), new Vector3(5, 0, 5), new Vector3(-5, 0, 5) };
        int[] indices = new int[] { 0, 2, 1, 0, 3, 2 };
        ShapeHandle ground = shapes.AddTriangles(points, indices);
        Entity floor = _builder.World.Place(new Vector3(0, 2, 0));
        _builder.World.Physics.AddBody(floor, BodyDescription.Of(BodyKindType.Static, ground));
        Entity crate = _builder.AddBody(shapes.AddBox(new Vector3(0.5f)), new Vector3(1, 4, 1));

        _builder.World.Run(2);

        shapes.GetKind(ground).Should().Be(ShapeKindType.Triangles);
        _builder.World.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(2.5f, 0.025f);
    }

    [Fact]
    public void ClosedTrianglesAreNamedAsOneSolidWhenTheGroundIsBuilt()
    {
        ShapeTable shapes = _builder.Build();
        Vector3[] points = new Vector3[] { Vector3.Zero, Vector3.UnitX, -Vector3.UnitZ, Vector3.UnitY };
        int[] indices = new int[] { 0, 2, 1, 0, 1, 3, 1, 2, 3, 0, 3, 2 };
        ShapeHandle open = shapes.AddTriangles(points, indices);
        ShapeHandle closed = shapes.AddClosedTriangles(points, indices);
        TriangleList openTriangles = new TriangleList();
        TriangleList closedTriangles = new TriangleList();

        shapes.WriteTriangles(open, Matrix4x4.Identity, openTriangles);
        shapes.WriteTriangles(closed, Matrix4x4.Identity, closedTriangles);

        shapes.GetKind(closed).Should().Be(ShapeKindType.Triangles);
        openTriangles.SolidCount.Should().Be(0);
        closedTriangles.SolidCount.Should().Be(1);
        closedTriangles.Solids[0].Should().Be(0);
        closedTriangles.Solids[1].Should().Be(4);
    }

    [Fact]
    public void TrianglesAreRefusedForADynamicBody()
    {
        ShapeTable shapes = _builder.Build();
        Vector3[] points = new Vector3[] { Vector3.Zero, Vector3.UnitX, Vector3.UnitZ };
        int[] indices = new int[] { 0, 2, 1 };
        ShapeHandle sheet = shapes.AddTriangles(points, indices);
        Entity entity = _builder.World.Place(Vector3.Zero);

        Action add = () => _builder.World.Physics.AddBody(entity, BodyDescription.Of(BodyKindType.Dynamic, sheet));

        add.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ACompoundStandsOnItsParts()
    {
        ShapeTable shapes = _builder.Build();
        ShapeHandle leg = shapes.AddBox(new Vector3(0.1f, 0.5f, 0.1f));
        ShapeHandle top = shapes.AddBox(new Vector3(1, 0.1f, 1));
        Transform left = Transform.Identity;
        left.Position = new Vector3(-0.8f, -0.5f, 0);
        Transform right = Transform.Identity;
        right.Position = new Vector3(0.8f, -0.5f, 0);
        Transform board = Transform.Identity;
        board.Position = new Vector3(0, 0.1f, 0);
        ShapeHandle table = shapes.AddCompound(new ShapeHandle[] { leg, leg, top }, new Transform[] { left, right, board });
        Entity entity = _builder.AddBody(table, new Vector3(0, 2, 0));

        _builder.World.Run(3);

        shapes.GetKind(table).Should().Be(ShapeKindType.Compound);
        _builder.World.Transforms.GetWorldPosition(entity).Y.Should().BeApproximately(1, 0.025f);
    }

    [Fact]
    public void TheMiddleOfAShapesMassIsWhereItWeighsMost()
    {
        ShapeTable shapes = _builder.Build();
        ShapeHandle small = shapes.AddBox(new Vector3(0.5f));
        ShapeHandle large = shapes.AddBox(new Vector3(0.5f, 0.5f, 1.5f));
        Transform before = Transform.Identity;
        before.Position = new Vector3(0, 0, 2);
        ShapeHandle both = shapes.AddCompound(new ShapeHandle[] { large, small }, new Transform[] { Transform.Identity, before });

        shapes.GetCenterOfMass(small).Length().Should().BeLessThan(1e-5f);
        Vector3 middle = shapes.GetCenterOfMass(both);
        middle.Z.Should().BeApproximately(0.5f, 1e-4f, "three quarters of it are the large one's");
    }

    [Fact]
    public void AHeldShapeOutlivesItsLastBodySoTheBodyCanBeMadeAgain()
    {
        ShapeTable shapes = _builder.Build();
        ShapeHandle box = shapes.AddBox(new Vector3(0.5f));
        Entity entity = _builder.AddBody(box, new Vector3(0, 2, 0));
        shapes.Release(box);
        BodyDescription description = _builder.World.Physics.GetDescription(entity);

        shapes.Hold(box);
        _builder.World.Physics.RemoveBody(entity);
        shapes.Contains(box).Should().BeTrue();
        _builder.World.Physics.AddBody(entity, in description);
        shapes.Drop(box);

        shapes.Contains(box).Should().BeTrue("its body is made with it again");
        _builder.World.Physics.RemoveBody(entity);
        shapes.Contains(box).Should().BeFalse();
    }

    [Fact]
    public void AReleasedShapeNobodyIsMadeWithGoesAtOnce()
    {
        ShapeTable shapes = _builder.Build();
        int before = shapes.Count;

        for (int i = 0; i < 100; i++)
        {
            ShapeHandle box = shapes.AddBox(new Vector3(0.5f));
            shapes.Release(box);
            shapes.Release(box);
        }

        shapes.Count.Should().Be(before);
    }

    [Fact]
    public void AnAreaKeepsAReleasedShapeUntilItGoes()
    {
        ShapeTable shapes = _builder.Build();
        PhysicsManager physics = _builder.World.Physics;
        ShapeHandle ball = shapes.AddSphere(2);
        Entity area = _builder.World.Place(Vector3.Zero);
        physics.Triggers.Add(area, ball, _builder.World.Tags.Declare("Area"), Tag.None);

        shapes.Release(ball);
        bool kept = shapes.Contains(ball);
        physics.Triggers.Remove(area);

        kept.Should().BeTrue();
        shapes.Contains(ball).Should().BeFalse();
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(1e-30f)]
    [InlineData(1e30f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AShapeOfASizeThatHoldsNoBodyIsRefused(float size)
    {
        ShapeTable shapes = _builder.Build();
        Vector3[] points = new Vector3[] { Vector3.Zero, new Vector3(1e7f / size, 0, 0), Vector3.UnitY, Vector3.UnitZ };
        int[] indices = new int[] { 0, 1, 2 };

        Action box = () => shapes.AddBox(new Vector3(1, size, 1));
        Action ball = () => shapes.AddSphere(size);
        Action capsule = () => shapes.AddCapsule(size, 2);
        Action triangles = () => shapes.AddTriangles(points, indices);

        box.Should().Throw<ArgumentException>();
        ball.Should().Throw<ArgumentException>();
        capsule.Should().Throw<ArgumentException>();
        if (!(size > 1))
        {
            triangles.Should().Throw<ArgumentException>();
        }
    }
}
