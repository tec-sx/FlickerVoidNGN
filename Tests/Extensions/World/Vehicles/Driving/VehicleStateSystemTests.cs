using System.Numerics;
using Straylight.Extensions.Vehicles.Seats;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Driving;

public class VehicleStateSystemTests
{
    [Fact]
    public void ADoorSwingsOpenAndShut()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity door = builder.Vehicles.FindPart(builder.Vehicle, "door.1L");
        Quaternion shut = builder.Game.Transforms.GetLocal(door).Rotation;

        builder.Vehicles.OpenDoor(builder.Vehicle, "door.1L", true).Should().BeTrue();
        builder.Vehicles.IsDoorOpen(builder.Vehicle, "door.1L").Should().BeTrue();
        builder.Run(0.17f);
        float half = Degrees(builder.Game.Transforms.GetLocal(door).Rotation);
        builder.Run(0.3f);

        half.Should().BeInRange(20, 45);
        Degrees(builder.Game.Transforms.GetLocal(door).Rotation).Should().BeApproximately(65, 0.1f);
        Vector3 edge = Vector3.Transform(new Vector3(0, 0, -1), builder.Game.Transforms.GetLocal(door).Rotation);
        edge.X.Should().BeGreaterThan(0.5f, "the left one opens to the left");
        builder.Vehicles.OpenDoor(builder.Vehicle, "door.1L", false);
        builder.Run(0.5f);
        builder.Game.Transforms.GetLocal(door).Rotation.Should().Be(shut);
    }

    [Fact]
    public void WhatIsNoDoorIsNotOpened()
    {
        using VehicleTableTestsBuilder builder = Car();

        builder.Vehicles.OpenDoor(builder.Vehicle, "body", true).Should().BeFalse();
        builder.Vehicles.OpenDoor(builder.Vehicle, "door.9", true).Should().BeFalse();
        builder.Vehicles.IsDoorOpen(builder.Vehicle, "door.9").Should().BeFalse();
    }

    [Fact]
    public void TheSteeringWheelTurnsWithTheLockAndTheDriversHandsWithIt()
    {
        using VehicleTableTestsBuilder builder = Car();
        Entity driver = builder.SitDown();
        builder.Run(0.1f);
        Entity wheel = builder.Vehicles.FindPart(builder.Vehicle, "steering");
        Vector3 straight;
        Vector3 turned;
        VehicleSeats.GetHands(builder.Vehicles.Get(builder.Vehicle), out straight, out _);
        Vector3.Distance(straight, new Vector3(0.51f, 0.83f, 0.29f)).Should().BeLessThan(0.01f);

        builder.Drive(0, 1);
        builder.Run(1);

        Degrees(builder.Game.Transforms.GetLocal(wheel).Rotation).Should().BeApproximately(120, 1);
        VehicleSeats.GetHands(builder.Vehicles.Get(builder.Vehicle), out turned, out _);
        turned.Y.Should().BeGreaterThan(straight.Y + 0.05f, "to the right, the left hand goes up over the wheel");
        builder.Game.Animation.Animators.ClearTarget(driver, "Arm.Left").Should().BeTrue("their arm reaches for it");
        builder.Run();
        builder.StandUp();
        builder.Game.Animation.Animators.ClearTarget(driver, "Arm.Left").Should().BeFalse("it reaches for nothing any more");
    }

    private static float Degrees(Quaternion rotation)
    {
        return float.RadiansToDegrees(2 * MathF.Acos(Math.Clamp(MathF.Abs(rotation.W), 0, 1)));
    }

    private static VehicleTableTestsBuilder Car()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        return builder;
    }
}
