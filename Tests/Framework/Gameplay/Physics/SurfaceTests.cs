using System.Numerics;
using AwesomeAssertions;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Xunit;

namespace Straylight.Framework.Gameplay.Physics.Tests;

/// <summary>The ground and walls the physics world gives for paths: obstacles' triangles where they stand, and where they changed.</summary>
public sealed class SurfaceTests
{
    private static readonly Bounds Everywhere = new Bounds(new Vector3(-1000), new Vector3(1000));

    [Fact]
    public void AStillBoxGivesItsSixFacesWhereItStands()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Box(new Vector3(3, 1, 0), BodyKindType.Static, new Vector3(1, 1, 2), PhysicsLayerType.Static, 0);
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(Everywhere, triangles);

        triangles.TriangleCount.Should().Be(12);
        for (int i = 0; i < triangles.PointCount; i++)
        {
            Vector3 point = triangles.GetPoint(i);
            point.X.Should().BeOneOf(2, 4);
            point.Y.Should().BeOneOf(0, 2);
            point.Z.Should().BeOneOf(-2, 2);
        }
    }

    [Fact]
    public void EveryFaceOfABoxTurnsOutward()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Vector3 middle = new Vector3(0, 5, 0);
        builder.Box(middle, BodyKindType.Static, new Vector3(1, 2, 3), PhysicsLayerType.Static, 0);
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(Everywhere, triangles);

        SurfaceTestsBuilder.FacesTurnOutward(triangles, middle).Should().BeTrue();
    }

    [Fact]
    public void ASphereAndACapsuleStandAsColumnsWhoseTopsFaceUp()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Entity post = builder.Place(new Vector3(0, 1, 0));
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, physics.Shapes.AddCapsule(0.5f, 2));
        physics.AddBody(post, description);
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(Everywhere, triangles);

        SurfaceTestsBuilder.FacesTurnOutward(triangles, new Vector3(0, 1, 0)).Should().BeTrue();
        SurfaceTestsBuilder.HighestPoint(triangles).Y.Should().BeApproximately(2, 0.001f);
        SurfaceTestsBuilder.UpFacingArea(triangles).Should().BeGreaterThan(MathF.PI * 0.25f);
    }

    [Fact]
    public void OnlyObstaclesOffTheCharacterLayerAreSurfaces()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Dynamic);
        Entity walker = builder.Place(new Vector3(3, 1, 0));
        BodyDescription capsule = BodyDescription.Of(BodyKindType.Kinematic, physics.Shapes.AddCapsule(0.3f, 1.8f));
        capsule.Layer = PhysicsLayerType.Character;
        capsule.IsObstacle = true;
        physics.AddBody(walker, capsule);
        Entity door = builder.Place(new Vector3(-3, 1, 0));
        BodyDescription leaf = BodyDescription.Of(BodyKindType.Dynamic, physics.Shapes.AddBox(new Vector3(0.5f, 1, 0.05f)));
        leaf.IsObstacle = true;
        physics.AddBody(door, leaf);
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(Everywhere, triangles);

        triangles.TriangleCount.Should().Be(12);
        SurfaceTestsBuilder.HighestPoint(triangles).X.Should().BeInRange(-3.5f, -2.5f);
    }

    [Fact]
    public void OnlySurfacesMeetingTheAreaAreGiven()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Box(new Vector3(0, 0.5f, 0), BodyKindType.Static, new Vector3(0.5f), PhysicsLayerType.Static, 0);
        builder.Box(new Vector3(20, 0.5f, 0), BodyKindType.Static, new Vector3(0.5f), PhysicsLayerType.Static, 0);
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(new Bounds(new Vector3(15, -1, -5), new Vector3(25, 5, 5)), triangles);

        triangles.TriangleCount.Should().Be(12);
        triangles.GetPoint(0).X.Should().BeGreaterThan(19);
    }

    [Fact]
    public void MeshesAndCompoundsGiveTheirOwnTriangles()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Vector3[] points = { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) };
        int[] indices = { 0, 1, 2, 0, 2, 3 };
        ShapeHandle ramp = physics.Shapes.AddTriangles(points, indices);
        ShapeHandle box = physics.Shapes.AddBox(new Vector3(0.5f));
        Transform[] places = { Transform.Identity, Transform.Identity };
        places[0].Position = new Vector3(-2, 0, 0);
        places[1].Position = new Vector3(2, 0, 0);
        ShapeHandle[] parts = { box, box };
        ShapeHandle pair = physics.Shapes.AddCompound(parts, places);
        physics.AddBody(builder.Place(new Vector3(0, 3, 0)), BodyDescription.Of(BodyKindType.Static, ramp));
        physics.AddBody(builder.Place(new Vector3(0, 10, 0)), BodyDescription.Of(BodyKindType.Static, pair));
        TriangleList triangles = new TriangleList();

        physics.GetSurfaces(Everywhere, triangles);

        triangles.TriangleCount.Should().Be(2 + 24);
        triangles.GetPoint(0).Should().Be(new Vector3(-1, 3, -1));
        physics.Shapes.GetBounds(pair).Min.Should().Be(new Vector3(-2.5f, -0.5f, -0.5f));
        physics.Shapes.GetBounds(pair).Max.Should().Be(new Vector3(2.5f, 0.5f, 0.5f));
    }

    [Fact]
    public void SurfacesAddedAndRemovedAreToldAtTheNextStepOnly()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Entity wall = builder.Box(new Vector3(4, 1, 0), BodyKindType.Static, new Vector3(0.5f, 1, 2), PhysicsLayerType.Static, 0);
        builder.Box(new Vector3(0, 5, 0), BodyKindType.Dynamic);

        physics.Step(PhysicsManager.StepSeconds);
        Bounds[] added = physics.SurfaceChanges.ToArray();
        physics.Step(PhysicsManager.StepSeconds);
        int quiet = physics.SurfaceChanges.Length;
        physics.RemoveBody(wall);
        physics.Step(PhysicsManager.StepSeconds);
        Bounds[] removed = physics.SurfaceChanges.ToArray();

        added.Should().ContainSingle();
        added[0].Min.Should().Be(new Vector3(3.5f, 0, -2));
        added[0].Max.Should().Be(new Vector3(4.5f, 2, 2));
        quiet.Should().Be(0);
        removed.Should().Equal(added);
    }

    [Fact]
    public void AnObstacleThatMovesIsToldBeforeAndAfterEachStepUntilItRests()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        builder.Floor();
        Entity crate = builder.Place(new Vector3(0, 2, 0));
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, physics.Shapes.AddBox(new Vector3(0.5f)));
        description.IsObstacle = true;
        physics.AddBody(crate, description);

        physics.Step(PhysicsManager.StepSeconds);
        int first = physics.SurfaceChanges.Length;
        physics.Step(PhysicsManager.StepSeconds);
        Bounds[] falling = physics.SurfaceChanges.ToArray();
        builder.Run(5);
        int resting = physics.SurfaceChanges.Length;

        first.Should().Be(2 + 2);
        falling.Should().HaveCount(2);
        falling[1].Min.Y.Should().BeLessThan(falling[0].Min.Y);
        resting.Should().Be(0);
    }

    [Fact]
    public void PuttingASurfaceSomewhereTellsWhereItWasAndWhereItIs()
    {
        using PhysicsManagerTestsBuilder builder = new PhysicsManagerTestsBuilder();
        PhysicsManager physics = builder.Build();
        Entity wall = builder.Box(new Vector3(0, 1, 0), BodyKindType.Static, new Vector3(1), PhysicsLayerType.Static, 0);
        physics.Step(PhysicsManager.StepSeconds);

        physics.SetPlace(wall, new Vector3(10, 1, 0), Quaternion.Identity);
        physics.Step(PhysicsManager.StepSeconds);

        physics.SurfaceChanges.Length.Should().Be(2);
        physics.SurfaceChanges[0].Center.X.Should().BeApproximately(0, 0.001f);
        physics.SurfaceChanges[1].Center.X.Should().BeApproximately(10, 0.001f);
    }
}
