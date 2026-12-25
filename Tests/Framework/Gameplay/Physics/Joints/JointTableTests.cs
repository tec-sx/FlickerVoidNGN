using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Joints;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Framework.Physics.Tests.Joints;

public sealed class JointTableTests : IDisposable
{
    private readonly JointTableTestsBuilder _builder = new JointTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADoorOnAHingeTurnsToItsTargetAtTheSpeedGiven()
    {
        JointTable joints = _builder.Build();
        Entity door = _builder.AddDoor();
        JointHandle hinge = joints.AddHinge(door, Entity.None, JointTableTestsBuilder.DoorHinge());

        joints.SetTarget(hinge, MathF.PI / 2, MathF.PI / 2);
        _builder.Run(0.5f);
        float halfway = joints.GetValue(hinge);
        _builder.Run(1);

        halfway.Should().BeApproximately(MathF.PI / 4, 0.05f);
        joints.GetValue(hinge).Should().BeApproximately(MathF.PI / 2, 0.01f);
        joints.IsAtTarget(hinge).Should().BeTrue();
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Quaternion rotation = _builder.World.Transforms.GetWorldRotation(door);
        MathF.Abs(Quaternion.Dot(rotation, turned)).Should().BeApproximately(1, 0.001f);
        Vector3 edge = _builder.World.Transforms.GetWorldPosition(door);
        edge.X.Should().BeApproximately(0, 0.02f);
        edge.Z.Should().BeApproximately(-0.5f, 0.02f);
    }

    [Fact]
    public void ATargetWithNoSpeedIsReachedAtOnceByTheMotor()
    {
        JointTable joints = _builder.Build();
        Entity door = _builder.AddDoor();
        JointHandle hinge = joints.AddHinge(door, Entity.None, JointTableTestsBuilder.DoorHinge());

        joints.SetTarget(hinge, -MathF.PI / 4, 0);
        _builder.Run(0.5f);

        joints.GetValue(hinge).Should().BeApproximately(-MathF.PI / 4, 0.01f);
    }

    [Fact]
    public void ATargetBeyondTheLimitsIsHeldToThem()
    {
        JointTable joints = _builder.Build();
        Entity door = _builder.AddDoor();
        JointHandle hinge = joints.AddHinge(door, Entity.None, JointTableTestsBuilder.DoorHinge());

        joints.SetTarget(hinge, 3, 1);

        joints.GetTarget(hinge).Should().BeApproximately(MathF.PI / 2, 0.0001f);
    }

    [Fact]
    public void APlatformOnASliderLiftsToItsHeightAndHoldsThereAgainstGravity()
    {
        JointTable joints = _builder.Build();
        Entity platform = _builder.AddPlatform();
        JointHandle lift = joints.AddSlider(platform, Entity.None, JointTableTestsBuilder.Lift());

        joints.SetTarget(lift, 2, 1);
        _builder.Run(3);
        float reached = _builder.World.Transforms.GetWorldPosition(platform).Y;
        _builder.Run(2);

        reached.Should().BeApproximately(3, 0.01f);
        _builder.World.Transforms.GetWorldPosition(platform).Y.Should().BeApproximately(3, 0.01f);
        joints.GetValue(lift).Should().BeApproximately(2, 0.01f);
    }

    [Fact]
    public void ACrateOnALiftedPlatformRidesUpWithIt()
    {
        JointTable joints = _builder.Build();
        Entity platform = _builder.AddPlatform();
        JointHandle lift = joints.AddSlider(platform, Entity.None, JointTableTestsBuilder.Lift());
        Entity crate = _builder.World.Box(new Vector3(0, 1.6f, 0), BodyKindType.Dynamic);
        _builder.Run(1);

        joints.SetTarget(lift, 2, 1);
        _builder.Run(4);

        _builder.World.Transforms.GetWorldPosition(crate).Y.Should().BeApproximately(3.6f, 0.03f);
    }

    [Fact]
    public void RemovingTheJointLetsThePlatformFall()
    {
        JointTable joints = _builder.Build();
        Entity platform = _builder.AddPlatform();
        JointHandle lift = joints.AddSlider(platform, Entity.None, JointTableTestsBuilder.Lift());
        _builder.Run(0.5f);

        joints.Remove(lift);
        _builder.Run(2);

        joints.Contains(lift).Should().BeFalse();
        joints.Count.Should().Be(0);
        _builder.World.Transforms.GetWorldPosition(platform).Y.Should().BeApproximately(0.1f, 0.03f);
    }

    [Fact]
    public void RemovingABodyRemovesTheJointsOnIt()
    {
        JointTable joints = _builder.Build();
        Entity door = _builder.AddDoor();
        JointHandle hinge = joints.AddHinge(door, Entity.None, JointTableTestsBuilder.DoorHinge());

        _builder.World.Physics.RemoveBody(door);

        joints.Contains(hinge).Should().BeFalse();
    }

    [Fact]
    public void ADoorHungOnAnotherBodyNamesItAndGoesWhenThatBodyGoes()
    {
        JointTable joints = _builder.Build();
        Entity frame = _builder.World.Box(new Vector3(-0.1f, 1.05f, 0), BodyKindType.Kinematic, new Vector3(0.05f, 1, 0.05f), PhysicsLayerType.Static, 0);
        Entity door = _builder.AddDoor();
        JointHandle hinge = joints.AddHinge(door, frame, JointTableTestsBuilder.DoorHinge());

        joints.GetBody(hinge).Should().Be(door);
        joints.GetParent(hinge).Should().Be(frame);
        joints.GetKind(hinge).Should().Be(JointKindType.Hinge);
        _builder.World.Physics.RemoveBody(frame);

        joints.Contains(hinge).Should().BeFalse();
    }

    [Fact]
    public void ABallHoldsAPointOfTwoBodiesTogetherAndLetsThemTurnEveryWay()
    {
        JointTable joints = _builder.Build();
        Entity post = _builder.World.Box(new Vector3(0, 4, 0), BodyKindType.Kinematic, new Vector3(0.05f, 0.05f, 0.05f), PhysicsLayerType.Static, 0);
        Entity lamp = _builder.World.Box(new Vector3(0.5f, 4, 0.5f), BodyKindType.Dynamic, new Vector3(0.1f, 0.1f, 0.1f), PhysicsLayerType.Moving, 0);
        Vector3 end = new Vector3(-0.5f, 0, -0.5f);

        JointHandle ball = joints.AddBall(lamp, post, end);
        joints.SetTarget(ball, 1, 1);
        _builder.Run(1.2f);

        joints.GetKind(ball).Should().Be(JointKindType.Ball);
        joints.GetValue(ball).Should().Be(0);
        Vector3 held = Vector3.Transform(end, _builder.World.Transforms.GetWorld(lamp));
        Vector3.Distance(held, new Vector3(0, 4, 0)).Should().BeLessThan(0.02f);
        _builder.World.Transforms.GetWorldPosition(lamp).Y.Should().BeLessThan(3.8f, "it swings down");
        joints.Remove(ball);
        joints.Count.Should().Be(0);
    }

    [Fact]
    public void OnlyADynamicBodyHangsOnAJoint()
    {
        JointTable joints = _builder.Build();
        Entity wall = _builder.World.Box(new Vector3(0, 1, 0), BodyKindType.Static);

        Action hang = () => joints.AddHinge(wall, Entity.None, JointTableTestsBuilder.DoorHinge());

        hang.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AJointThatHangsOnNothingIsRefused()
    {
        JointTable joints = _builder.Build();
        Entity door = _builder.AddDoor();
        HingeDescription noAxis = JointTableTestsBuilder.DoorHinge();
        noAxis.Axis = Vector3.Zero;
        HingeDescription far = JointTableTestsBuilder.DoorHinge();
        far.Point = new Vector3(1e30f, 0, 0);
        SliderDescription endless = JointTableTestsBuilder.Lift();
        endless.Max = float.PositiveInfinity;

        Action first = () => joints.AddHinge(door, Entity.None, noAxis);
        Action second = () => joints.AddHinge(door, Entity.None, far);
        Action third = () => joints.AddSlider(door, Entity.None, endless);
        Action own = () => joints.AddHinge(door, door, JointTableTestsBuilder.DoorHinge());

        first.Should().Throw<ArgumentException>();
        second.Should().Throw<ArgumentException>();
        third.Should().Throw<ArgumentException>();
        own.Should().Throw<ArgumentException>();
        joints.Count.Should().Be(0);
    }
}
