using System.Numerics;
using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Joints;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Physics.Tests;

public sealed class PhysicsScenesTests
{
    private readonly PhysicsScenesTestsBuilder _builder = new PhysicsScenesTestsBuilder();

    [Fact]
    public void AScenesBodiesAreasAndJointsAreRead()
    {
        using Game game = _builder.Build();
        PhysicsManager physics = game.Physics;

        Entity ground = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Ground);
        Entity crate = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate);
        Entity second = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Second);
        Entity keeper = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Keeper);
        Entity yard = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Yard);
        Entity door = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Door);
        physics.GetKind(ground).Should().Be(BodyKindType.Static);
        physics.GetLayer(ground).Should().Be(PhysicsLayerType.Static);
        physics.IsObstacle(ground).Should().BeTrue();
        physics.GetKind(crate).Should().Be(BodyKindType.Dynamic);
        physics.GetDescription(crate).Mass.Should().Be(20);
        physics.GetDescription(second).Friction.Should().Be(0.8f);
        physics.GetDescription(second).Restitution.Should().Be(0.1f);
        physics.GetKind(keeper).Should().Be(BodyKindType.Kinematic);
        physics.GetLayer(keeper).Should().Be(PhysicsLayerType.Character);
        physics.IsObstacle(keeper).Should().BeTrue();
        physics.Shapes.GetSize(physics.GetShape(keeper)).Should().Be(new Vector3(0.3f, 1.8f, 0));
        physics.Triggers.GetKind(yard).Should().Be(game.Tags.Get("Area.Yard"));
        physics.Triggers.GetActivatedBy(yard).Should().Be(game.Tags.Get("Role.Keeper"));
        physics.Joints.GetKind(physics.GetJoint(door)).Should().Be(JointKindType.Hinge);
        physics.BodyCount.Should().Be(5);
    }

    [Fact]
    public void BodiesOfTheSameSizeShareOneShape()
    {
        using Game game = _builder.Build();
        PhysicsManager physics = game.Physics;

        ShapeHandle crate = physics.GetShape(PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate));
        ShapeHandle second = physics.GetShape(PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Second));

        crate.Should().Be(second);
        physics.Shapes.Count.Should().Be(5);
    }

    [Fact]
    public void ABodyOfAnUnknownKindIsStaticAndOneWithNoShapeIsLeftOut()
    {
        _builder.WithScene("Scenes/Bad.slscene", """
            {
              "entities": [
                { "id": "0000000000000001", "name": "Floating", "rigidBody": { "kind": "floating", "shape": { "box": [1, 1, 1] } } },
                { "id": "0000000000000002", "name": "Shapeless", "rigidBody": { "kind": "dynamic" } },
                { "id": "0000000000000003", "name": "Nowhere", "trigger": { "kind": "Area.Nowhere", "shape": { "sphere": 1 } } }
              ]
            }
            """);

        using Game game = _builder.Build("Scenes/Bad.slscene");

        game.Physics.BodyCount.Should().Be(1);
        game.Physics.Triggers.Count.Should().Be(0);
        string told = _builder.Told();
        told.Should().Contain("'floating' is none of static, kinematic, dynamic, so static is used").And.Contain("Shapeless").And.Contain("Nowhere");
    }

    [Fact]
    public void BodiesStandStillWhileTheGameIsNotPlaying()
    {
        using Game game = _builder.NotPlaying().Build();
        Entity crate = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate);

        PhysicsScenesTestsBuilder.Run(game, 1);
        float stood = game.Transforms.GetWorldPosition(crate).Y;
        game.Play();
        PhysicsScenesTestsBuilder.Run(game, 2);

        stood.Should().Be(3);
        game.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(0.4f, 0.025f);
    }

    [Fact]
    public void ASaveKeepsWhereTheBodiesWereHowFastTheyMovedAndWhereTheJointsWereGoing()
    {
        using Game game = _builder.Build();
        Entity door = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Door);
        game.Physics.Joints.SetTarget(game.Physics.GetJoint(door), 1.2f, 1);
        PhysicsScenesTestsBuilder.Run(game, 0.4f);
        game.Saves.Write("Test", SaveKindType.Manual);
        PhysicsScenesTestsBuilder.Run(game, 1.0f / 60);
        Entity crate = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate);
        Vector3 place = game.Transforms.GetWorldPosition(crate);
        Vector3 velocity = game.Physics.GetVelocity(crate);
        PhysicsScenesTestsBuilder.Run(game, 1.5f);
        game.Physics.Joints.SetTarget(game.Physics.GetJoint(door), 0, 0);

        game.Saves.Load("Test", out string problem).Should().BeTrue(problem);
        PhysicsScenesTestsBuilder.Run(game, 1.0f / 60);

        Entity laidCrate = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate);
        JointHandle laidHinge = game.Physics.GetJoint(PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Door));
        velocity.Y.Should().BeLessThan(-2);
        game.Transforms.GetWorldPosition(laidCrate).Should().Be(place);
        game.Physics.GetVelocity(laidCrate).Y.Should().BeApproximately(velocity.Y, 0.0001f);
        game.Physics.Joints.GetTarget(laidHinge).Should().BeApproximately(1.2f, 0.0001f);
        game.Physics.Joints.GetSpeed(laidHinge).Should().Be(1);
    }

    [Fact]
    public void AKeeperInTheYardIsHeardThereAgainAfterASaveIsLaidBack()
    {
        using Game game = _builder.Build();
        PhysicsScenesTestsBuilder.Run(game, 0.1f);
        bool inside = game.Physics.Triggers.IsInside(PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Yard), PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Keeper));
        game.Saves.Write("Test", SaveKindType.Manual);
        PhysicsScenesTestsBuilder.Run(game, 1.0f / 60);

        game.Saves.Load("Test", out string problem).Should().BeTrue(problem);
        PhysicsScenesTestsBuilder.Run(game, 0.1f);

        inside.Should().BeTrue();
        game.Physics.Triggers.IsInside(PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Yard), PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Keeper)).Should().BeTrue();
    }

    [Fact]
    public void ATriggerWithoutItsOwnShapeTakesItsVolumesAndWritesNone()
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000004", "name": "Keeper", "transform": { "position": [1.5, 0.9, 0] }, "tags": [ "Role.Keeper" ], "rigidBody": { "kind": "kinematic", "layer": "character", "shape": { "capsule": [0.3, 1.8] } } },
                { "id": "0000000000000005", "name": "Yard", "transform": { "position": [0, 1, 0] }, "volume": { "shape": "box", "size": [4, 2, 4] }, "trigger": { "kind": "Area.Yard", "activatedBy": "Role.Keeper" } }
              ]
            }
            """;
        using Game game = _builder.WithScene("Scenes/Volume.slscene", scene).Build("Scenes/Volume.slscene");
        PhysicsScenesTestsBuilder.Run(game, 0.1f);
        Entity yard = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Yard);
        Entity keeper = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Keeper);

        game.Physics.Shapes.GetSize(game.Physics.Triggers.GetShape(yard)).Should().Be(new Vector3(2, 1, 2));
        game.Physics.Triggers.IsInside(yard, keeper).Should().BeTrue("the keeper stands inside the volume's box");
        game.Scenes.Save(game.Scenes.Main!, "Scenes/Copy.slscene");
        string written = ReadText("Scenes/Copy.slscene");
        written.Should().Contain("\"volume\"").And.Contain("\"trigger\"");
        written.Should().NotContain("{\"box\"", "the trigger takes the volume's shape and writes none of its own");
    }

    [Fact]
    public void ASceneWrittenBackReadsAsTheSameBodiesAreasAndJoints()
    {
        using Game game = _builder.NotPlaying().Build();
        Scene yard = game.Scenes.Main!;

        game.Scenes.Save(yard, "Scenes/Copy.slscene");
        string written = ReadText("Scenes/Copy.slscene");
        using Game copy = new PhysicsScenesTestsBuilder().WithScene("Scenes/Copy.slscene", written).NotPlaying().Build("Scenes/Copy.slscene");

        written.Should().Contain("\"rigidBody\"").And.Contain("\"trigger\"").And.Contain("\"joint\"");
        copy.Physics.BodyCount.Should().Be(5);
        copy.Physics.Triggers.Count.Should().Be(1);
        copy.Physics.Joints.Count.Should().Be(1);
        Entity keeper = PhysicsScenesTestsBuilder.Find(copy, PhysicsScenesTestsBuilder.Keeper);
        copy.Physics.GetLayer(keeper).Should().Be(PhysicsLayerType.Character);
        copy.Physics.GetDescription(PhysicsScenesTestsBuilder.Find(copy, PhysicsScenesTestsBuilder.Second)).Friction.Should().Be(0.8f);
        copy.Physics.Joints.GetDescription(copy.Physics.GetJoint(PhysicsScenesTestsBuilder.Find(copy, PhysicsScenesTestsBuilder.Door)), out Vector3 point, out Vector3 axis, out float min, out float max, out float _);
        point.Should().Be(new Vector3(-0.5f, 0, 0));
        axis.Should().Be(Vector3.UnitY);
        min.Should().BeApproximately(-MathF.PI / 2, 0.0001f);
        max.Should().BeApproximately(MathF.PI / 2, 0.0001f);
    }

    [Fact]
    public void ADestroyedEntityLeavesThePhysicsAtTheFramesEnd()
    {
        using Game game = _builder.Build();
        Entity crate = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Crate);
        Entity door = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Door);
        Entity yard = PhysicsScenesTestsBuilder.Find(game, PhysicsScenesTestsBuilder.Yard);

        game.Entities.Destroy(crate);
        game.Entities.Destroy(door);
        game.Entities.Destroy(yard);
        PhysicsScenesTestsBuilder.Run(game, 1.0f / 60);

        game.Physics.HasBody(crate).Should().BeFalse();
        game.Physics.HasBody(door).Should().BeFalse();
        game.Physics.Joints.Count.Should().Be(0);
        game.Physics.Triggers.Has(yard).Should().BeFalse();
    }

    private string ReadText(string path)
    {
        using Stream stream = _builder.Files.OpenRead(path);
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData("\"trigger\": { \"shape\": { \"sphere\": 1 }, \"kind\": 4 }", "kind is a number, not a text")]
    [InlineData("\"trigger\": { \"shape\": { \"sphere\": 1 }, \"kind\": \"Area.Yard\", \"activatedBy\": [] }", "needs a declared tag as its kind, and as its activatedBy")]
    [InlineData("\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1 }, \"restitution\": 1e30 }", "restitution")]
    [InlineData("\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1e30 } }", "10 km")]
    [InlineData("\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1 } }, \"joint\": { \"type\": {} }", "type")]
    [InlineData("\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1 } }, \"joint\": { \"axis\": [0, 0, 0] }", "axis")]
    [InlineData("\"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1 } }, \"joint\": { \"parent\": \"0000000000000009\" }", "not on itself")]
    public void AWrongRowIsToldAndTheSceneGoesOn(string rows, string told)
    {
        string scene = "{ \"entities\": [ { \"id\": \"0000000000000009\", \"transform\": { \"position\": [0, 5, 0] }, " + rows + " }, { \"id\": \"000000000000000a\", \"transform\": { \"position\": [9, 5, 0] }, \"rigidBody\": { \"kind\": \"dynamic\", \"shape\": { \"sphere\": 1 } } } ] }";
        using Game game = _builder.WithScene("Scenes/Wrong.slscene", scene).Build("Scenes/Wrong.slscene");

        PhysicsScenesTestsBuilder.Run(game, 0.5f);

        _builder.Told().Should().Contain(told).And.NotContain("threw");
        Entity other = PhysicsScenesTestsBuilder.Find(game, 10);
        game.Transforms.GetWorldPosition(other).Y.Should().BeLessThan(5);
    }
}
