using System.Numerics;
using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Tests.Towing;

public class VehicleTowingTests
{
    [Theory]
    [InlineData("SmallCar")]
    [InlineData("Van")]
    [InlineData("Truck")]
    public void ATrailerNamedByTheSceneFollowsWhatTowsIt(string name)
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder(name).Build();
        builder.Towing.GetTrailer(builder.World.Vehicle).Should().Be(builder.Trailer);
        builder.Towing.GetTractor(builder.Trailer).Should().Be(builder.World.Vehicle);
        Vector3 from = builder.PlaceOf(builder.Trailer);

        builder.World.Drive(1);
        builder.World.Run(6);

        builder.PlaceOf(builder.Trailer).Z.Should().BeGreaterThan(from.Z + 20);
        builder.Gap.Should().BeLessThan(0.03f);
        builder.LeanOf(builder.Trailer).Should().BeLessThan(4);
        builder.World.LogText().Should().NotContain("trailer");
        builder.World.Write(builder.World.Vehicle).Should().Contain("\"trailer\":\"" + VehicleTowingTestsBuilder.TrailerId + "\"");
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": " + (builder.World.Speed * 3.6f) + " km/h after 6 s, trailer leans " + builder.LeanOf(builder.Trailer));
    }

    [Fact]
    public void AloneItLeansOnItsJockeyWheelAndSleeps()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched().Build();

        builder.World.Run(4);

        builder.LeanOf(builder.Trailer).Should().BeInRange(0.5f, 4);
        builder.World.Physics.Wheels.IsResting(builder.Trailer).Should().BeTrue();
    }

    [Fact]
    public void HitchingLiftsItsDrawbarOntoTheBallAndIsTold()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched(1.2f).Build();
        Entity van = builder.World.Vehicle;

        builder.Towing.FindTrailer(van).Should().Be(builder.Trailer);
        builder.Towing.Hitch(builder.Trailer, van).Should().BeTrue();

        builder.Gap.Should().BeLessThan(0.01f);
        builder.World.Run(1);
        builder.Gap.Should().BeLessThan(0.01f);
        builder.World.Told.Should().Contain(told => told.Type == VehicleEventType.Hitched && told.Vehicle == van && told.Who == builder.Trailer);
        builder.Towing.Hitch(builder.Trailer, van).Should().BeFalse("it hangs there already");
        builder.Towing.FindTrailer(van).Should().Be(Entity.None);
    }

    [Fact]
    public void OneTooFarOrNoTrailerIsNotTaken()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched(2).Build();
        Entity van = builder.World.Vehicle;

        builder.Towing.Hitch(builder.Trailer, van).Should().BeFalse();
        builder.Towing.Hitch(van, builder.Trailer).Should().BeFalse();
        builder.Towing.Hitch(van, van).Should().BeFalse();
        builder.Towing.FindTrailer(van).Should().Be(Entity.None);
    }

    [Theory]
    [InlineData("Van", 0.9f, HitchStateType.Ready)]
    [InlineData("Van", 2.5f, HitchStateType.TooFar)]
    [InlineData("Van", 7, HitchStateType.NoTrailer)]
    [InlineData("Motorcycle", 0.9f, HitchStateType.NoBall)]
    public void ADriverIsToldOfATrailerNearAndWhyItCannotBeHungOn(string name, float back, HitchStateType expected)
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder(name).Unhitched(back).Build();

        HitchStateType state = builder.Towing.GetHitchState(builder.World.Vehicle, out Entity trailer);

        state.Should().Be(expected);
        trailer.Should().Be(expected == HitchStateType.NoTrailer ? Entity.None : builder.Trailer);
    }

    [Fact]
    public void ATrailerIsHungOnAndLetGoOnlySlowly()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched(0.9f).Build();
        Entity van = builder.World.Vehicle;

        builder.World.Physics.SetVelocity(van, new Vector3(0, 0, 4));
        builder.World.Run(2f / 60);
        builder.Towing.GetHitchState(van, out _).Should().Be(HitchStateType.TooFast);

        builder.Towing.Hitch(builder.Trailer, van).Should().BeTrue("a scene and a script may, at any speed");
        builder.World.Drive(0, 0, 1);
        builder.World.Run(2);
        builder.Towing.GetHitchState(van, out _).Should().Be(HitchStateType.Hitched);
        builder.World.Drive(1);
        builder.World.Run(3);
        builder.Towing.GetHitchState(van, out _).Should().Be(HitchStateType.TooFast);
    }

    [Fact]
    public void ATrailerThatHangsOnAnotherOrLiesOnItsSideIsNotForTheTaking()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched(0.9f).WithAnotherVanAt(2.2f).Build();
        Entity van = builder.World.Vehicle;
        Entity other = builder.World.Find(VehicleTowingTestsBuilder.OtherId);

        builder.World.Vehicles.Park(builder.Trailer, builder.PlaceOf(builder.Trailer) + new Vector3(1.1f, 0, 0), Quaternion.Identity);
        builder.Towing.Hitch(builder.Trailer, other).Should().BeTrue();
        builder.Towing.GetHitchState(van, out Entity taken).Should().Be(HitchStateType.Taken);
        taken.Should().Be(builder.Trailer);
        builder.Towing.Unhitch(other);

        Vector3 place = builder.PlaceOf(builder.Trailer) + new Vector3(0, 1.2f, -1);
        builder.World.Vehicles.Park(builder.Trailer, place, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1.9f));
        builder.World.Run(5);
        builder.Towing.GetHitchState(van, out _).Should().Be(HitchStateType.Overturned);
    }

    [Fact]
    public void LetGoItStaysWhereItStands()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Build();
        Entity trailer = builder.Trailer;

        builder.Towing.Unhitch(builder.World.Vehicle);
        builder.World.Drive(1);
        builder.World.Run(3);

        builder.Towing.GetTractor(trailer).Should().Be(Entity.None);
        builder.PlaceOf(trailer).Z.Should().BeInRange(-6, -4);
        builder.World.Place.Z.Should().BeGreaterThan(5);
        builder.World.Told.Should().Contain(told => told.Type == VehicleEventType.Unhitched && told.Who == trailer);
    }

    [Theory]
    [InlineData("SmallCar")]
    [InlineData("Van")]
    [InlineData("Truck")]
    public void WithTheWheelLetGoItGoesBackStraight(string name)
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder(name).Build();
        builder.World.Drive(1, 0.35f);
        builder.World.Run(3);
        float bent = MathF.Abs(builder.Angle);

        builder.World.Drive(-1);
        builder.World.Run(9);

        bent.Should().BeGreaterThan(3);
        builder.World.Speed.Should().BeLessThan(-3);
        MathF.Abs(builder.Angle).Should().BeLessThan(2);
        builder.Gap.Should().BeLessThan(0.03f);
        TestContext.Current.TestOutputHelper!.WriteLine(name + ": bent " + bent + ", left " + builder.Angle + " degrees at " + builder.World.Speed + " m/s");
    }

    [Theory]
    [InlineData("SmallCar", 1)]
    [InlineData("Van", 1)]
    [InlineData("Van", -1)]
    [InlineData("Truck", 1)]
    public void GoingBackTheWheelTurnsTheTrailerAndNeverFoldsIt(string name, float side)
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder(name).Build();
        float from = builder.Yaw(builder.Trailer);
        float most = 0;

        builder.World.Drive(-1, side);
        for (int i = 0; i < 8 * 60; i++)
        {
            builder.World.Run();
            most = MathF.Max(most, MathF.Abs(builder.Angle));
        }

        float turned = 0;
        float before = builder.Yaw(builder.Trailer);
        for (int i = 0; i < 60; i++)
        {
            builder.World.Run();
            float now = builder.Yaw(builder.Trailer);
            turned += MathF.IEEERemainder(now - before, 360);
            before = now;
        }

        TestContext.Current.TestOutputHelper!.WriteLine(name + ": at most " + most + " degrees, turns " + turned + " degrees a second from " + from);
        most.Should().BeInRange(12, 40);
        (turned * side).Should().BeGreaterThan(5, "its tail goes the way the wheel is turned");
    }

    [Theory]
    [InlineData("Van", 19, 12)]
    [InlineData("Truck", 16, 15.5f)]
    public void ItBrakesWithWhatTowsItAndFullLockAtFullSpeedNeverRollsEither(string name, float fast, float metres)
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder(name).Build();
        builder.World.SpeedUp(50 / 3.6f);
        Vector3 from = builder.World.Place;
        builder.World.Drive(0, brake: 1);
        builder.World.RunUntilSlower(0.05f);
        float stopped = Vector3.Distance(from, builder.World.Place);
        float angle = builder.Angle;
        builder.World.SpeedUp(fast);
        float leaned = 0;
        float side = 1;
        for (int i = 0; i < 12 * 60; i++)
        {
            if (i % 180 == 179)
            {
                side = -side;
            }

            builder.World.Drive(1, side);
            builder.World.Run();
            leaned = MathF.Max(leaned, MathF.Max(builder.World.Lean, builder.LeanOf(builder.Trailer)));
        }

        TestContext.Current.TestOutputHelper!.WriteLine(name + " stops from 50 km/h in " + stopped + " m, bent " + angle + "; leans " + leaned);
        stopped.Should().BeInRange(metres * 0.85f, metres * 1.15f);
        MathF.Abs(angle).Should().BeLessThan(3);
        leaned.Should().BeLessThan(12);
    }

    [Fact]
    public void ParkedOnAStreetOfOneInFiveBothStayAndSleep()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().OnASlope(0.2f).Build();
        builder.World.StandUp();
        builder.World.Run(2);
        Vector3 from = builder.PlaceOf(builder.Trailer);

        builder.World.Run(20);

        Vector3.Distance(from, builder.PlaceOf(builder.Trailer)).Should().BeLessThan(0.03f);
        builder.World.Physics.Wheels.IsResting(builder.Trailer).Should().BeTrue();
        builder.World.Physics.Wheels.IsResting(builder.World.Vehicle).Should().BeTrue();
    }

    [Fact]
    public void ItsLampsShineAsTheVansDo()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Build();
        Entity van = builder.World.Vehicle;

        builder.World.Vehicles.Lamps.SetOn(van, true);
        builder.World.Vehicles.Lamps.SetIndicators(van, IndicatorType.Left);

        builder.World.Vehicles.Lamps.IsOn(builder.Trailer).Should().BeTrue();
        builder.World.Vehicles.Lamps.GetIndicators(builder.Trailer).Should().Be(IndicatorType.Left);
        builder.Towing.Unhitch(builder.Trailer);
        builder.World.Vehicles.Lamps.IsOn(builder.Trailer).Should().BeFalse();
        builder.World.Vehicles.Lamps.IsOn(van).Should().BeTrue();
    }

    [Fact]
    public void ParkedSomewhereElseTheVanTakesItAlongAndATrailerParkedAloneIsLetGo()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Build();
        Quaternion left = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);

        builder.World.Vehicles.Park(builder.World.Vehicle, new Vector3(40, 0, 30), left);
        builder.World.Run(1);

        builder.Gap.Should().BeLessThan(0.02f);
        builder.PlaceOf(builder.Trailer).X.Should().BeApproximately(35.1f, 0.2f);
        builder.World.Vehicles.Park(builder.Trailer, new Vector3(-20, 0, 0), Quaternion.Identity);
        builder.Towing.GetTrailer(builder.World.Vehicle).Should().Be(Entity.None);
    }

    [Fact]
    public void ASaveInTheMiddleOfATurnComesBackHitched()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Unhitched().Build();
        builder.Towing.Hitch(builder.Trailer, builder.World.Vehicle);
        builder.World.Drive(1, 0.6f);
        builder.World.Run(3);
        Vector3 at = builder.PlaceOf(builder.Trailer);
        float angle = builder.Angle;
        builder.World.Save();
        builder.Towing.Unhitch(builder.Trailer);
        builder.World.Run(2);

        builder.World.LoadSaved();

        builder.Towing.GetTrailer(builder.World.Vehicle).Should().Be(builder.Trailer);
        Vector3.Distance(at, builder.PlaceOf(builder.Trailer)).Should().BeLessThan(0.4f);
        builder.Angle.Should().BeApproximately(angle, 4);
        builder.World.Run(1);
        builder.Gap.Should().BeLessThan(0.03f);
    }

    [Fact]
    public void AVanMadeAgainKeepsItAndOneTakenAwayLeavesItStanding()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Build();
        VehicleFile file = builder.World.Vehicles.GetFile(builder.World.Vehicle);

        builder.World.Vehicles.Set(builder.World.Vehicle, file);
        builder.World.Run(1);
        builder.Towing.GetTrailer(builder.World.Vehicle).Should().Be(builder.Trailer);
        builder.Gap.Should().BeLessThan(0.02f);
        builder.World.Vehicles.Remove(builder.World.Vehicle);
        builder.World.Run(1);

        builder.Towing.GetTractor(builder.Trailer).Should().Be(Entity.None);
        builder.World.Physics.Joints.Count.Should().Be(0);
    }

    [Fact]
    public void TowingAllocatesNothing()
    {
        using VehicleTowingTestsBuilder builder = new VehicleTowingTestsBuilder().Build();
        builder.World.Drive(-1, 0.5f);
        builder.World.Run(2);

        Allocations.Least(() => builder.World.Game.RunFrame()).Should().Be(0);
    }
}
