using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Input;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Driving.Tests;

[Collection("Driving")]
public class DrivingKitTests
{
    [Fact]
    public void ThePlayerWalksToTheDoorOpensItAndSitsDownToDrive()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.HasDrivingKeys.Should().BeFalse();

        builder.Boardings.Enter(builder.Player, builder.Car, -1, false).Should().BeTrue();
        builder.Run(0.5f);
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.Walking);
        builder.Boardings.GetVehicle(builder.Player).Should().Be(builder.Car);

        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.Opening, 10);
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1L").Should().BeTrue();
        builder.PlaceOf(builder.Player).X.Should().BeInRange(1, 2);

        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.Entering, 1);
        builder.PlaceOf(builder.Player).X.Should().BeGreaterThan(0.8f, "they slide in from where they stood");
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.Seated, 1);
        builder.Run();

        builder.Vehicles.Seats.GetOccupant(builder.Car, 0).Should().Be(builder.Player);
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1L").Should().BeFalse();
        builder.Vehicles.IsDriven(builder.Car).Should().BeTrue();
        builder.HasDrivingKeys.Should().BeTrue();
        builder.Boardings.Count.Should().Be(0);
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void TheKeysDriveSteerBrakeLightAndGetOut()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.GetIn();

        builder.Hold(Key.W);
        builder.Run(3);
        builder.Kit.Reading.Vehicle.Should().Be(builder.Car);
        builder.Kit.Reading.Speed.Should().BeInRange(20, 60);
        builder.Hold(Key.D);
        builder.Run(1);
        builder.PlaceOf(builder.Car).X.Should().BeLessThan(-0.3f, "right of the nose is -X");
        builder.LetGo(Key.D);
        builder.Press(Key.L);
        builder.Vehicles.Lamps.IsOn(builder.Car).Should().BeTrue();
        builder.Kit.Reading.IsLit.Should().BeTrue();
        builder.LetGo(Key.W);
        builder.Hold(Key.Space);
        builder.Run(0.5f);
        builder.Kit.Reading.IsHandBrakeOn.Should().BeTrue();
        builder.LetGo(Key.Space);

        builder.Press(Key.E);
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.Stopping, "nobody jumps out of a car that rolls");
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.None, 6);
        builder.Run();

        builder.Vehicles.IsDriven(builder.Car).Should().BeFalse();
        Vector3.Distance(builder.PlaceOf(builder.Player), builder.PlaceOf(builder.Car)).Should().BeInRange(1, 3);
        builder.PlaceOf(builder.Player).Y.Should().BeApproximately(0.9f, 0.05f);
        builder.HasDrivingKeys.Should().BeFalse();
        builder.Kit.Reading.Vehicle.IsNone.Should().BeTrue();
        builder.Run(3);
        builder.Vehicles.IsParked(builder.Car).Should().BeTrue();
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void AKeyHangsATrailerNearOnAndLetsItGoOnlyWhileSlow()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithTrailerBehind(5);
        builder.Build();
        builder.GetIn();
        builder.Kit.Reading.Trailer.Should().Be(HitchStateType.Ready);
        builder.Kit.Reading.IsTowing.Should().BeFalse();

        builder.Press(Key.T);
        builder.Kit.Reading.Trailer.Should().Be(HitchStateType.Hitched);
        builder.Kit.Reading.IsTowing.Should().BeTrue();
        builder.Vehicles.Towing.GetTrailer(builder.Car).Should().Be(builder.Trailer);

        builder.Hold(Key.W);
        builder.Run(3);
        builder.Kit.Reading.Trailer.Should().Be(HitchStateType.TooFast);
        builder.Press(Key.T);
        builder.Vehicles.Towing.GetTrailer(builder.Car).Should().Be(builder.Trailer, "nobody lets go of one at speed");

        builder.LetGo(Key.W);
        builder.Hold(Key.Down);
        builder.RunUntil(() => builder.Kit.Reading.Trailer == HitchStateType.Hitched, 6);
        builder.Press(Key.T);
        builder.Vehicles.Towing.GetTrailer(builder.Car).IsNone.Should().BeTrue();
        builder.Kit.Reading.IsTowing.Should().BeFalse();
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void ATrailerOutOfReachIsNotHungOnAndSaysSo()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithTrailerBehind(7);
        builder.Build();
        builder.GetIn();

        builder.Press(Key.T);

        builder.Vehicles.Towing.GetTrailer(builder.Car).IsNone.Should().BeTrue();
        HitchTexts.GetReason(in builder.Kit.Reading).Text.Should().Be("Back up closer");
        HitchTexts.GetName(in builder.Kit.Reading).Text.Should().Be("Hitch trailer");
    }

    [Fact]
    public void ThePictureLooksAheadWidensWithTheSpeedAndNeverTurns()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        Entity before = builder.Director.Live;
        Quaternion turn = builder.Game.Transforms.GetWorldRotation(before);
        builder.GetIn();
        builder.Run(1);
        Entity camera = builder.Director.Live;
        camera.Should().NotBe(before);
        builder.Game.Direction!.Cameras.GetZoom(camera).Should().BeApproximately(1, 0.01f);
        float ahead = Ahead(builder, camera);
        ahead.Should().BeApproximately(0, 0.1f);

        builder.Hold(Key.W);
        builder.Run(8);
        builder.Game.Direction.Cameras.GetZoom(camera).Should().BeInRange(0.7f, 0.85f);
        Ahead(builder, camera).Should().BeInRange(5, 14);
        Quaternion.Dot(builder.Game.Transforms.GetWorldRotation(camera), turn).Should().BeApproximately(1, 0.0001f);

        builder.LetGo(Key.W);
        builder.Boardings.Leave(builder.Player);
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.None, 10);
        builder.Run(1);
        builder.Director.Live.Should().Be(before);
        builder.Game.Entities.IsAlive(camera).Should().BeFalse();
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void AWalkIsGivenUpWhenThePlayerGoesElsewhereAndWhenTheVehicleIsLockedOrDrivesOff()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithFriendAt(3, 3);
        builder.Build();
        builder.Boardings.Enter(builder.Player, builder.Car, -1, false).Should().BeTrue();
        builder.Run(0.3f);
        builder.Game.Navigation.Movers.MoveTo(builder.Player, new Vector3(8, 0, 6), false);
        builder.Run(0.1f);
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.None);
        builder.Run(5);
        builder.PlaceOf(builder.Player).X.Should().BeGreaterThan(7, "the new way is theirs");

        builder.Boardings.Enter(builder.Player, builder.Car, -1, false).Should().BeTrue();
        builder.Run(0.3f);
        builder.Vehicles.SetLocked(builder.Car, true);
        builder.Run(0.1f);
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.None);
        builder.Boardings.Enter(builder.Player, builder.Car, -1, false).Should().BeFalse();
        builder.Vehicles.SetLocked(builder.Car, false);

        builder.Boardings.Enter(builder.Player, builder.Car, 1, false).Should().BeTrue();
        Entity friend = builder.Find(DrivingKitTestsBuilder.FriendId);
        builder.Vehicles.Seats.Seat(builder.Car, 0, friend).Should().BeTrue();
        VehicleControls controls = new VehicleControls { Throttle = 1 };
        builder.Vehicles.SetControls(builder.Car, in controls);
        builder.Run(1);
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.None);
        builder.HasDrivingKeys.Should().BeFalse("the friend drives, not the player");
    }

    [Fact]
    public void APassengerGetsInBesideTheDriverAndOutOnlyOnceItStands()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithFriendAt(-4, 1);
        builder.Build();
        builder.GetIn();
        Entity friend = builder.Find(DrivingKitTestsBuilder.FriendId);
        builder.Boardings.Enter(friend, builder.Car, -1, true).Should().BeTrue();
        builder.RunUntil(() => builder.Boardings.GetState(friend) == BoardingStateType.Seated, 10);
        int seat;
        builder.Vehicles.Seats.TryFindSeatOf(friend, out _, out seat).Should().BeTrue();
        seat.Should().NotBe(0);

        builder.Hold(Key.W);
        builder.Run(2);
        builder.Boardings.Leave(friend).Should().BeTrue();
        builder.Run(1);
        builder.Boardings.GetState(friend).Should().Be(BoardingStateType.Stopping, "a passenger does not brake");
        builder.LetGo(Key.W);
        builder.Hold(Key.Down);
        builder.RunUntil(() => builder.Boardings.GetState(friend) == BoardingStateType.None, 10);
        builder.Vehicles.Seats.IsSeated(friend).Should().BeFalse();
        builder.Vehicles.IsDriven(builder.Car).Should().BeTrue();
    }

    [Fact]
    public void WithAWallAtTheDriversDoorThePlayerGoesInByTheOther()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithPlayerAt(-5, 0).WithWall(1.6f, 0, 0.3f, 3);
        builder.Build();
        builder.Boardings.Enter(builder.Player, builder.Car, 0, false).Should().BeTrue();
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.Opening, 10);
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1R").Should().BeTrue();
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.Seated, 2);
        builder.Vehicles.Seats.GetOccupant(builder.Car, 0).Should().Be(builder.Player);
    }

    [Fact]
    public void ASaveMadeWhileDrivingIsDrivenOnFrom()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.GetIn();
        builder.Hold(Key.W);
        builder.Run(2);
        builder.LetGo(Key.W);
        builder.SaveAndLoad();
        builder.Run(0.5f);

        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.Seated);
        builder.HasDrivingKeys.Should().BeTrue();
        builder.Kit.Reading.Vehicle.Should().Be(builder.Car);
        builder.Game.Direction!.Follows.Has(builder.Director.Live).Should().BeTrue();
        builder.Boardings.Leave(builder.Player);
        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.None, 8);
        builder.Run(1);
        builder.Director.Live.Should().Be(builder.Find(DrivingKitTestsBuilder.CameraId));
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void RulesSendPeopleInAndOutAndAskWhoSits()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        EffectList enter = Read(builder, "[ { \"type\": \"enterVehicle\", \"seat\": \"Driver\" } ]");
        EffectList leave = Read(builder, "[ { \"type\": \"leaveVehicle\" } ]");
        RuleContext context = new RuleContext(builder.Player, builder.Car, builder.Game.Facts, builder.Game.EntityTags, builder.Game.Entities);
        enter.Apply(in context);
        builder.RunUntil(() => builder.Vehicles.IsDriven(builder.Car), 12);
        builder.Run(1);
        leave.Apply(in context);
        builder.RunUntil(() => !builder.Vehicles.IsDriven(builder.Car), 5);
        builder.LogText().Should().BeEmpty();
    }

    [Theory]
    [InlineData(BoardingStateType.Entering)]
    [InlineData(BoardingStateType.Stopping)]
    [InlineData(BoardingStateType.Leaving)]
    public void WhoIsPutElsewhereByAStoryOnTheWayInOrOutStaysThere(BoardingStateType state)
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.GoTo(state);

        builder.Vehicles.Seats.Unseat(builder.Player, new Vector3(9, 0, 9), Quaternion.Identity).Should().BeTrue();
        builder.Run(1);

        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.None);
        builder.PlaceOf(builder.Player).Should().Be(new Vector3(9, 0.9f, 9));
        builder.HasDrivingKeys.Should().BeFalse();
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1L").Should().BeFalse();
    }

    [Theory]
    [InlineData(BoardingStateType.Opening)]
    [InlineData(BoardingStateType.Entering)]
    [InlineData(BoardingStateType.Leaving)]
    public void TheDoorOfOneDestroyedOnTheWayIsShut(BoardingStateType state)
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.GoTo(state);
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1L").Should().BeTrue();

        builder.Game.Entities.Destroy(builder.Player);
        builder.Run(1);

        builder.Boardings.Count.Should().Be(0);
        builder.Vehicles.IsDoorOpen(builder.Car, "door.1L").Should().BeFalse();
        builder.Vehicles.Seats.GetOccupant(builder.Car, 0).IsNone.Should().BeTrue();
        builder.HasDrivingKeys.Should().BeFalse();
    }

    [Fact]
    public void NothingIsSavedWhileADoorStandsOpenForSomeone()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.Game.Saves.CanSave.Should().BeTrue();
        foreach (BoardingStateType state in new[] { BoardingStateType.Opening, BoardingStateType.Entering, BoardingStateType.Leaving })
        {
            builder.GoTo(state);
            builder.Game.Saves.CanSave.Should().BeFalse("the door would stand open for good in a save made while {0}", state);
        }

        builder.RunUntil(() => builder.Boardings.GetState(builder.Player) == BoardingStateType.None, 2);
        builder.Run();
        builder.Game.Saves.CanSave.Should().BeTrue();
    }

    [Theory]
    [InlineData(BoardingStateType.Walking)]
    [InlineData(BoardingStateType.Entering)]
    [InlineData(BoardingStateType.Seated)]
    [InlineData(BoardingStateType.Leaving)]
    public void WhoeverTheSceneIsLeftWithIsOnTheirOwnFeetInTheNext(BoardingStateType state)
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Files.Add("Next.slscene", "{ \"entities\": [ { \"id\": \"0000000000000021\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [30, 1, 30] } } } ] }");
        builder.Build();
        builder.GoTo(state);
        Entity player = builder.Player;
        builder.Game.Scenes.SetTraveller(player, true);

        builder.Game.Scenes.Travel("Next.slscene", Tag.None);
        builder.Run(1);

        builder.Game.Entities.IsAlive(player).Should().BeTrue("the player travels");
        builder.Boardings.Count.Should().Be(0);
        builder.Vehicles.Count.Should().Be(0);
        builder.Boardings.GetState(player).Should().Be(BoardingStateType.None);
        builder.Game.Transforms.GetParent(player).IsNone.Should().BeTrue();
        builder.Game.Physics.HasBody(player).Should().BeTrue();
        builder.HasDrivingKeys.Should().BeFalse();
        builder.Game.Saves.CanSave.Should().BeTrue();
    }

    [Fact]
    public void AVehicleDestroyedAtTheWheelGivesTheKeysAndThePictureBack()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithTrailerBehind(5);
        builder.Build();
        builder.GetIn();
        builder.Press(Key.T);
        builder.Vehicles.Towing.GetTrailer(builder.Car).Should().Be(builder.Trailer);
        builder.Hold(Key.W);
        builder.Run(2);

        builder.Game.Entities.Destroy(builder.Car);
        builder.Run(3);

        builder.HasDrivingKeys.Should().BeFalse();
        builder.Vehicles.Towing.GetTractor(builder.Trailer).IsNone.Should().BeTrue();
        builder.Vehicles.IsParked(builder.Trailer).Should().BeTrue();
        builder.Boardings.GetState(builder.Player).Should().Be(BoardingStateType.None);
        builder.Game.Transforms.GetParent(builder.Player).IsNone.Should().BeTrue();
        builder.Director.Live.Should().Be(builder.Find(DrivingKitTestsBuilder.CameraId));
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void ASceneLeftAndEnteredTenTimesLeavesNothingBehind()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithTrailerBehind(5);
        builder.Build();
        builder.GetIn();
        builder.Press(Key.T);
        builder.Vehicles.Wear.Detach(builder.Car, "bumper.front");
        builder.SaveAndLoad();
        int entities = builder.Game.Entities.Count;
        int shapes = builder.Game.Physics.Shapes.Count;
        for (int i = 0; i < 10; i++)
        {
            builder.SaveAndLoad();
        }

        builder.Game.Entities.Count.Should().Be(entities);
        builder.Game.Physics.Shapes.Count.Should().Be(shapes);
        builder.Vehicles.Count.Should().Be(2);
        builder.HasDrivingKeys.Should().BeTrue();
        builder.Vehicles.Towing.GetTrailer(builder.Car).Should().Be(builder.Trailer);
    }

    [Fact]
    public void DrivingAllocatesNothing()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder();
        builder.Build();
        builder.GetIn();
        builder.Hold(Key.W);
        builder.Run(2);
        long least = long.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            builder.Game.Engine.Time.Advance(TimeSpan.FromSeconds(DrivingKitTestsBuilder.FrameSeconds));
            builder.Game.RunFrame();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        least.Should().Be(0);
    }

    private static EffectList Read(DrivingKitTestsBuilder builder, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return builder.Game.Rules.ReadEffects(document.RootElement);
    }

    private static float Ahead(DrivingKitTestsBuilder builder, Entity camera)
    {
        Vector3 eye = builder.PlaceOf(camera);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(camera));
        Vector3 seen = eye + (forward * (eye.Y / -forward.Y));
        return seen.Z - builder.PlaceOf(builder.Car).Z;
    }
}
