using System.Diagnostics;
using System.Numerics;
using Straylight.Extensions.Vehicles.Driving;
using Straylight.Framework.Entities;
using Straylight.Tests;

namespace Straylight.Extensions.Vehicles.Tests.Driving;

public class VehicleDriveSystemTests
{
    [Fact]
    public void ItGoesBackOnlyOnceItStands()
    {
        using VehicleTableTestsBuilder builder = Driven();
        builder.SpeedUp(10);
        builder.Drive(-1);
        builder.Run(0.1f);
        float slowest = 10;
        for (int i = 0; i < 60 * 12; i++)
        {
            float before = builder.Speed;
            builder.Run();
            if (builder.Speed > 0.6f)
            {
                builder.Speed.Should().BeLessThan(before + 0.01f, "it brakes");
            }

            slowest = MathF.Min(slowest, builder.Speed);
        }

        float reverse = builder.Vehicles.GetFile(builder.Vehicle).Drive.ReverseSpeed;
        slowest.Should().BeInRange(-reverse - 0.2f, -reverse * 0.8f);
    }

    [Fact]
    public void LeftByItsDriverItBrakesStandsAndIsParked()
    {
        using VehicleTableTestsBuilder builder = Driven();
        builder.SpeedUp(10);
        Vector3 from = builder.Place;
        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeTrue();
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeFalse();

        builder.StandUp();
        builder.Run(6);

        builder.Vehicles.IsDriven(builder.Vehicle).Should().BeFalse();
        builder.Vehicles.IsParked(builder.Vehicle).Should().BeTrue();
        builder.Physics.Wheels.IsResting(builder.Vehicle).Should().BeTrue();
        Vector3.Distance(from, builder.Place).Should().BeInRange(6, 20);
    }

    [Fact]
    public void WhatADriverAskedGoesWithThem()
    {
        using VehicleTableTestsBuilder builder = Driven();
        builder.Drive(1);
        builder.Run(1);
        builder.StandUp();
        builder.Run(6);

        builder.SitDown();
        builder.Run(3);

        builder.Speed.Should().BeInRange(-0.01f, 0.01f);
    }

    [Fact]
    public void ItsWheelsAreDrawnAsTheyRollAndSteer()
    {
        using VehicleTableTestsBuilder builder = Driven();
        builder.Drive(0.4f, 1);
        builder.Run(3);

        Entity left = builder.Vehicles.FindPart(builder.Vehicle, "wheel.1L");
        Entity right = builder.Vehicles.FindPart(builder.Vehicle, "wheel.1R");
        Entity rear = builder.Vehicles.FindPart(builder.Vehicle, "wheel.2L");
        Vector3 across = Vector3.Transform(Vector3.UnitX, builder.Game.Transforms.GetLocal(left).Rotation);
        float turned = float.RadiansToDegrees(MathF.Atan2(-across.Z, across.X));
        turned.Should().BeInRange(-36, -15, "it is steered to the right, less as it goes faster");
        Vector3 other = Vector3.Transform(-Vector3.UnitX, builder.Game.Transforms.GetLocal(right).Rotation);
        Vector3.Dot(across, other).Should().BeGreaterThan(0.99f, "the one on the right is drawn turned round");
        Vector3 straight = Vector3.Transform(Vector3.UnitX, builder.Game.Transforms.GetLocal(rear).Rotation);
        straight.X.Should().BeGreaterThan(0.999f);
        Quaternion before = builder.Game.Transforms.GetLocal(rear).Rotation;
        builder.Run();
        MathF.Abs(Quaternion.Dot(before, builder.Game.Transforms.GetLocal(rear).Rotation)).Should().BeLessThan(0.99999f, "it rolls");
    }

    [Fact]
    public void AFrameOfDrivingMakesNothing()
    {
        using VehicleTableTestsBuilder builder = Driven();
        builder.Drive(0.7f, 0.3f);
        builder.Run(2);

        long made = Allocations.Least(() => builder.Run(1));

        made.Should().Be(0);
    }

    [Fact]
    public void FiveHundredParkedVehiclesCostNothingToSpeakOf()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad();
        for (int i = 0; i < 500; i++)
        {
            int column = i % 25;
            int row = i / 25;
            builder.WithVehicle(VehicleTableTestsBuilder.TestFile, new Vector3((column - 12) * 4, 0, row * 8), id: (0x1000 + i).ToString("x16"));
        }

        using (builder)
        {
            builder.Build();
            builder.Run(2);
            builder.Physics.Wheels.Listening.Should().Be(0);
            Straylight.Framework.FrameTime time = new Straylight.Framework.FrameTime(1f / 60, 1f / 60, 2, 120);
            VehicleDriveSystem drive = new VehicleDriveSystem(builder.Game, builder.Vehicles);
            VehicleStateSystem state = new VehicleStateSystem(builder.Game, builder.Vehicles);
            double least = double.MaxValue;
            for (int i = 0; i < 20; i++)
            {
                long from = Stopwatch.GetTimestamp();
                drive.Update(in time);
                state.Update(in time);
                least = Math.Min(least, Stopwatch.GetElapsedTime(from).TotalMilliseconds);
            }

            TestContext.Current.TestOutputHelper!.WriteLine("500 parked: " + least + " ms");
            least.Should().BeLessThan(0.05);
        }
    }

    private static VehicleTableTestsBuilder Driven()
    {
        VehicleTableTestsBuilder builder = new VehicleTableTestsBuilder().WithRoad().WithPreset("SmallCar");
        builder.Build();
        builder.SitDown();
        builder.Run(1);
        return builder;
    }
}
