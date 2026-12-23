using System.Numerics;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Driving.Tests;

/// <summary>People with bones and limbs, of 0.85 to 1.15 of the Creatures kit's person, in every seat of the vehicles that come with the engine.</summary>
[Collection("Driving")]
public class SeatedPeopleTests
{
    // The person's head over the hips, and how far a sole is under the foot's joint.
    private const float Head = 0.935f;
    private const float Sole = 0.08f;

    public static TheoryData<string, float> People()
    {
        TheoryData<string, float> data = new TheoryData<string, float>();
        foreach (string file in new string[] { "SmallCar", "Van", "Truck", "Motorcycle" })
        {
            data.Add(file, 0.85f);
            data.Add(file, 1);
            data.Add(file, 1.15f);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(People))]
    public void EveryoneSitsWithTheirHeadUnderTheRoofTheirFeetOnTheirRestsAndTheirHandsOnWhatTheyHold(string file, float size)
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithVehicle(file).WithPeople(4, size);
        builder.Build();
        VehicleSeat[] seats = builder.Vehicles.GetFile(builder.Car).Seats;
        for (int i = 0; i < seats.Length; i++)
        {
            builder.Vehicles.Seats.Seat(builder.Car, i, builder.PersonAt(i)).Should().BeTrue();
        }

        builder.Run(0.5f);

        for (int i = 0; i < seats.Length; i++)
        {
            VehicleSeat seat = seats[i];
            Entity who = builder.PersonAt(i);
            string where = file + "'s " + seat.Id + " of size " + size + ": ";
            Vector3 left = InCar(builder, who, "thigh_l");
            Vector3 hips = (left + InCar(builder, who, "thigh_r")) / 2;
            Vector3 neck = InCar(builder, who, "head");
            Vector3 top = hips + (Vector3.Normalize(neck - hips) * Head * size);
            Vector3 foot = InCar(builder, who, "foot_l") - new Vector3(0, Sole * size, 0);
            (hips.Y - seat.Sit.Y).Should().BeInRange(0.06f, 0.13f, where + "the hips are on the seat");
            foot.Y.Should().BeApproximately(seat.LeftFoot.Y, 0.03f, where + "the sole is on its rest");
            foot.Z.Should().BeInRange(seat.LeftFoot.Z - 0.12f, seat.LeftFoot.Z + 0.03f, where + "the foot is at its rest or as near as the leg reaches");
            foot.X.Should().BeApproximately(seat.LeftFoot.X, 0.03f, where + "the foot is at its side");
            if (seat.Roof > 0)
            {
                top.Y.Should().BeLessThan(seat.Roof + 0.02f, where + "the head is under the roof");
            }

            if (seat.HasHands)
            {
                Vector3.Distance(InCar(builder, who, "hand_l"), seat.LeftHand).Should().BeLessThan(0.13f, where + "the hand is on it");
                Vector3.Distance(InCar(builder, who, "hand_r"), seat.RightHand).Should().BeLessThan(0.13f, where + "the hand is on it");
            }
        }
    }

    [Theory]
    [InlineData("SmallCar", 0.85f)]
    [InlineData("SmallCar", 1.15f)]
    [InlineData("Truck", 1)]
    public void TheDriversHandsStayOnTheWheelAsItTurns(string file, float size)
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithVehicle(file).WithPeople(1, size);
        builder.Build();
        Entity who = builder.PersonAt(0);
        builder.Vehicles.Seats.Seat(builder.Car, 0, who).Should().BeTrue();
        builder.Vehicles.SetControls(builder.Car, new VehicleControls { Steer = 1 });
        VehicleFile read = builder.Vehicles.GetFile(builder.Car);
        VehicleMove move = read.Parts[read.FindPart("steering")].Move;
        Entity wheel = builder.Vehicles.FindPart(builder.Car, "steering");
        float turnedBy = 0;
        float farthest = 0;
        for (int i = 0; i < 90; i++)
        {
            builder.Run();
            Quaternion turned = builder.Game.Transforms.GetLocal(wheel).Rotation;
            Vector3 hold = move.Pivot + Vector3.Transform(read.Seats[0].LeftHand - move.Pivot, turned);
            Vector3 hand = InCar(builder, who, "hand_l");
            farthest = MathF.Max(farthest, Vector3.Distance(hand, hold));
            turnedBy = float.RadiansToDegrees(2 * MathF.Acos(Math.Clamp(MathF.Abs(turned.W), 0, 1)));
        }

        turnedBy.Should().BeGreaterThan(60);
        farthest.Should().BeLessThan(0.2f, "a short arm reaches short of the far side of the rim at full lock, by a hand's length");
    }

    [Fact]
    public void WhoGetsInByTheDoorIsSeatedAndWhoGetsOutStandsWithTheirLimbsTheirOwn()
    {
        using DrivingKitTestsBuilder builder = new DrivingKitTestsBuilder().WithPeople(1, 1);
        builder.Build();
        Entity who = builder.PersonAt(0);
        AnimatorTable animators = builder.Game.Animation.Animators;

        builder.Boardings.Enter(who, builder.Car, 0, false).Should().BeTrue();
        builder.RunUntil(() => builder.Boardings.GetState(who) == BoardingStateType.Entering, 12);
        builder.Run(0.2f);
        float onTheWay = InCar(builder, who, "thigh_l").X;
        builder.RunUntil(() => builder.Boardings.GetState(who) == BoardingStateType.Seated, 2);
        builder.Run(0.1f);
        float seated = InCar(builder, who, "thigh_l").Y;
        builder.Boardings.Leave(who).Should().BeTrue();
        builder.RunUntil(() => builder.Boardings.GetState(who) == BoardingStateType.None, 5);
        builder.Run(0.2f);

        onTheWay.Should().BeInRange(0.6f, 1.4f);
        seated.Should().BeInRange(0.42f, 0.55f);
        InCar(builder, who, "thigh_l").Y.Should().BeApproximately(0.93f, 0.03f, "they stand");
        animators.ClearTarget(who, "Leg.Left").Should().BeFalse("nothing holds their limbs any more");
        animators.ClearTarget(who, "Arm.Left").Should().BeFalse();
    }

    private static Vector3 InCar(DrivingKitTestsBuilder builder, Entity who, string joint)
    {
        Vector3 place;
        builder.Game.Animation.Animators.TryGetJoint(who, joint, out place, out _).Should().BeTrue();
        Matrix4x4 back;
        Matrix4x4.Invert(builder.Game.Transforms.GetWorld(builder.Car), out back);
        return Vector3.Transform(place, back);
    }
}
