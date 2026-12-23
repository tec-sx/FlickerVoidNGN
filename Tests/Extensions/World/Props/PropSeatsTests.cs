using System.Numerics;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Tests;

public class PropSeatsTests
{
    private const string Ada = "00000000000000a1";
    private const string Bram = "00000000000000a2";
    private const string Other = "00000000000000c2";

    [Fact]
    public void OneSentToAChairWalksThereTurnsAndSitsWithTheirMiddleOnTheSeat()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPerson(Ada, new Vector3(0, 0, 4)).Build();
        Entity ada = builder.Find(Ada);
        PropSeats seats = builder.Props.Seats;
        builder.Run(0.5f);
        bool sent = seats.Send(ada, builder.Prop, 0, false);
        SeatStateType coming = seats.GetState(ada);
        builder.Run(6);

        sent.Should().BeTrue();
        coming.Should().Be(SeatStateType.Coming);
        seats.GetState(ada).Should().Be(SeatStateType.Seated);
        builder.WasTold(PropEventType.Sat).Should().BeTrue();
        Vector3 middle = builder.Game.Transforms.GetWorldPosition(ada);
        middle.X.Should().BeApproximately(0, 0.02f);
        middle.Y.Should().BeApproximately(0.555f, 0.01f, "the hips are 9 cm over the seat");
        middle.Z.Should().BeApproximately(-0.03f, 0.01f, "the back is at the chair's");
        Vector3 ahead = Vector3.Transform(Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(ada));
        ahead.Z.Should().BeGreaterThan(0.99f, "they look the way the chair does");
        builder.Place.Length().Should().BeLessThan(0.02f, "a chair one comes to is not pushed about");
        builder.Physics.HasBody(ada).Should().BeTrue("one who sits can be pointed at");
    }

    [Fact]
    public void WhoIsToldToGoGetsUpFirstAndThenGoes()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPerson(Ada, new Vector3(0, 0, 2)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Props.Seats.Seat(ada, builder.Prop, 0).Should().BeTrue();
        builder.Run(1);
        MoverTable movers = builder.Game.Navigation.Movers;
        movers.MoveTo(ada, new Vector3(3, 0, 3), false);
        builder.Run(0.5f);
        SeatStateType rising = builder.Props.Seats.GetState(ada);
        builder.Run(5);

        rising.Should().Be(SeatStateType.Rising);
        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.None);
        Vector3.Distance(movers.GetGround(ada), new Vector3(3, 0, 3)).Should().BeLessThan(0.1f);
        builder.WasTold(PropEventType.Stood).Should().BeTrue();
        builder.Props.GetFlags(builder.Prop).Should().NotHaveFlag(PropFlags.Seated);
        builder.Physics.GetKind(builder.Prop).Should().Be(Framework.Physics.Bodies.BodyKindType.Dynamic, "the chair is loose again");
    }

    [Fact]
    public void ASeatIsOnePersonsFromWhenTheyAreSentAndTheNextTakesTheOther()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Bench").WithPerson(Ada, new Vector3(2, 0, 3)).WithPerson(Bram, new Vector3(-2, 0, 3)).Build();
        Entity ada = builder.Find(Ada);
        Entity bram = builder.Find(Bram);
        PropSeats seats = builder.Props.Seats;
        builder.Run(0.5f);
        Entity prop;
        int first;
        int second;
        seats.TryFindSeat(new Vector3(2, 0, 3), 10, ada, Tag.None, out prop, out first).Should().BeTrue();
        seats.Send(ada, prop, first, false).Should().BeTrue();
        bool stolen = seats.Send(bram, prop, first, false);
        seats.TryFindSeat(new Vector3(2, 0, 3), 10, bram, Tag.None, out prop, out second).Should().BeTrue();
        seats.Send(bram, prop, second, false).Should().BeTrue();
        bool third = seats.TryFindSeat(Vector3.Zero, 10, Entity.None, Tag.None, out _, out _);
        builder.Run(6);

        stolen.Should().BeFalse();
        second.Should().NotBe(first);
        third.Should().BeFalse("both are taken");
        seats.GetState(ada).Should().Be(SeatStateType.Seated);
        seats.GetState(bram).Should().Be(SeatStateType.Seated);
        float apart = Vector3.Distance(builder.Game.Transforms.GetWorldPosition(ada), builder.Game.Transforms.GetWorldPosition(bram));
        apart.Should().BeApproximately(0.58f, 0.02f);
    }

    [Fact]
    public void WhoIsSentElsewhereOnTheWayGivesTheSeatUp()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPerson(Ada, new Vector3(0, 0, 5)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Props.Seats.Send(ada, builder.Prop, 0, false);
        builder.Run(1);
        builder.Game.Navigation.Movers.MoveTo(ada, new Vector3(5, 0, 5), false);
        builder.Run(4);

        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.None);
        builder.Props.Seats.IsFree(builder.Prop, 0, Entity.None).Should().BeTrue();
        Vector3.Distance(builder.Game.Navigation.Movers.GetGround(ada), new Vector3(5, 0, 5)).Should().BeLessThan(0.1f);
    }

    [Fact]
    public void AChairAtATableIsSatOnFromItsSide()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPreset("Table", new Vector3(0, 0, 0.62f), Other).WithPerson(Ada, new Vector3(0, 0, 4)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Props.Seats.Send(ada, builder.Prop, 0, false).Should().BeTrue();
        Vector3 stand = builder.Game.Navigation.Movers.GetDestination(ada);
        builder.Run(10);

        MathF.Abs(stand.X).Should().BeInRange(0.4f, 1, "before it is the table");
        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.Seated);
    }

    [Fact]
    public void WhatBreaksUnderSomebodyGetsThemUpAndIsNoSeat()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPerson(Ada, new Vector3(0, 0, 2)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Props.Seats.Seat(ada, builder.Prop, 0);
        builder.Run(0.5f);
        builder.Props.Break(builder.Prop, Vector3.Zero, 8, Entity.None).Should().BeTrue();
        builder.Run(2);

        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.None);
        builder.Game.Navigation.Movers.GetGround(ada).Y.Should().BeApproximately(0, 0.05f);
        builder.Props.Seats.FindFreeSeat(builder.Prop, Vector3.Zero, ada).Should().Be(-1);
    }

    [Fact]
    public void ATiredOneOfAStateTreeSitsDownSomewhereRestsAndGetsUp()
    {
        const string Tree = "{ \"turnSeconds\": 0.5, \"states\": [ { \"name\": \"Test.Tired\", \"conditions\": [ { \"type\": \"seatFree\", \"radius\": 12 } ], \"tasks\": [ { \"type\": \"sit\", \"radius\": 12 }, { \"type\": \"wait\", \"seconds\": 6 } ], \"transitions\": [ { \"on\": \"completed\", \"to\": \"Test.Up\" } ] }, { \"name\": \"Test.Up\", \"tasks\": [ { \"type\": \"wait\", \"seconds\": 60 } ] } ] }";
        PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Stool", new Vector3(3, 0, 0)).WithPerson(Ada, Vector3.Zero);
        builder.Files.Add("Trees/Tired.slstates", Tree);
        using (builder.Build())
        {
            Entity ada = builder.Find(Ada);
            builder.Run(0.5f);
            builder.Game.Behaviour.Add(ada, builder.Game.Behaviour.LoadTree("Trees/Tired.slstates"));
            builder.Run(5);
            SeatStateType rests = builder.Props.Seats.GetState(ada);
            builder.Run(6);

            rests.Should().Be(SeatStateType.Seated);
            builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.None);
            builder.LogText().Should().BeEmpty();
        }
    }

    [Fact]
    public void AnEffectSitsDownWhoAsksAndAnotherGetsThemUp()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Chair").WithPerson(Ada, new Vector3(0, 0, 2)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Do("[ { \"type\": \"sit\" } ]", builder.Prop, ada);
        builder.Run(5);
        SeatStateType sits = builder.Props.Seats.GetState(ada);
        builder.Do("[ { \"type\": \"standUp\" } ]", Entity.None, ada);
        builder.Run(2);

        sits.Should().Be(SeatStateType.Seated);
        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.None);
    }

    [Fact]
    public void ASaveKeepsWhoSitsWhere()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom().WithPreset("Bench").WithPerson(Ada, new Vector3(0, 0, 2)).Build();
        Entity ada = builder.Find(Ada);
        builder.Run(0.5f);
        builder.Props.Seats.Seat(ada, builder.Prop, 1);
        builder.Run(0.5f);
        Vector3 sat = builder.Game.Transforms.GetWorldPosition(ada);
        builder.Save();
        builder.Props.Seats.Leave(ada);
        builder.Run(3);
        builder.LoadSaved();
        builder.Run(0.5f);

        ada = builder.Find(Ada);
        builder.Props.Seats.GetState(ada).Should().Be(SeatStateType.Seated);
        builder.Props.Seats.IsFree(builder.Prop, 1, Entity.None).Should().BeFalse();
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(ada), sat).Should().BeLessThan(0.01f);
    }

    [Theory]
    [InlineData(0.43f, 0.42f, 0.42f)]
    [InlineData(0.43f, 0.42f, 0.30f)]
    [InlineData(0.24f, 0.23f, 0.40f)]
    public void ASeatedLegStandsOnTheGroundOrHangsAndNeitherIsLongerThanItIs(float thigh, float calf, float height)
    {
        SeatedLeg leg = SeatedLeg.Find(thigh, calf, height, 0);

        leg.Knee.Length().Should().BeApproximately(thigh, 0.001f);
        Vector2.Distance(leg.Knee, leg.Foot).Should().BeApproximately(calf, 0.001f);
        leg.Knee.Y.Should().BeGreaterThan(-0.05f, "a thigh lies on the seat");
        leg.Foot.Y.Should().BeGreaterThanOrEqualTo(-height - 0.001f, "no foot is in the ground");
        leg.Foot.X.Should().BeGreaterThan(leg.Knee.X * 0.6f);
    }

    [Fact]
    public void AHundredPeopleLookForASeatAndSitAtNoAllocationAndLittleTime()
    {
        PropTableTestsBuilder builder = new PropTableTestsBuilder().WithRoom();
        for (int i = 0; i < 100; i++)
        {
            string chair = (0xC00 + i).ToString("x16");
            string person = (0xA00 + i).ToString("x16");
            Vector3 place = new Vector3(((i % 10) * 1.4f) - 6.3f, 0, ((i / 10) * 1.4f) - 6.3f);
            builder.WithPreset("Chair", place, chair).WithPerson(person, place + new Vector3(0, 0, 0.6f));
        }

        using (builder.Build())
        {
            PropSeats seats = builder.Props.Seats;
            builder.Run(0.5f);
            Entity[] people = new Entity[100];
            for (int i = 0; i < 100; i++)
            {
                people[i] = builder.Find((0xA00 + i).ToString("x16"));
            }

            Entity prop;
            int seat;
            seats.TryFindSeat(Vector3.Zero, 10, people[0], Tag.None, out prop, out seat);
            long before = GC.GetAllocatedBytesForCurrentThread();
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < 100; i++)
            {
                seats.TryFindSeat(builder.Game.Transforms.GetWorldPosition(people[i]), 20, people[i], Tag.None, out prop, out seat);
            }

            double search = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMicroseconds;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            for (int i = 0; i < 100; i++)
            {
                seats.TryFindSeat(builder.Game.Transforms.GetWorldPosition(people[i]), 20, people[i], Tag.None, out prop, out seat).Should().BeTrue();
                seats.Seat(people[i], prop, seat).Should().BeTrue();
            }

            builder.Run(1);
            started = System.Diagnostics.Stopwatch.GetTimestamp();
            before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                seats.Update(PropTableTestsBuilder.FrameSeconds);
            }

            double sitting = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMicroseconds / 100;
            long later = GC.GetAllocatedBytesForCurrentThread() - before;
            TestContext.Current.SendDiagnosticMessage("100 searches " + search + " us; 100 seated a frame " + sitting + " us");
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "seats-cost.txt"), "100 searches " + search + " us; 100 seated a frame " + sitting + " us");
            seats.Sitters.Length.Should().Be(100);
            allocated.Should().Be(0);
            later.Should().Be(0);
            search.Should().BeLessThan(50000);
        }
    }
}
