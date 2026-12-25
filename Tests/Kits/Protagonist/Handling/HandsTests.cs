using System.Numerics;
using Straylight.Extensions.Props;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Handling.Tests;

public class HandsTests
{
    [Fact]
    public void ACrateIsPickedUpCarriedAlongAndPutWhereItIsPointed()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Crate", new Vector3(0, 0, 0.9f)).Build();
        builder.Do("[{ \"type\": \"pickUpProp\" }]", builder.Prop);
        builder.Hands.GetHeld(builder.Person).Should().Be(builder.Prop);
        builder.Run(1);
        builder.Place.Y.Should().BeApproximately(0.75f, 0.05f);

        builder.Walk(new Vector3(1.4f, 0, 0), 2);
        builder.Place.X.Should().BeApproximately(2.8f, 0.3f);
        builder.Hands.PutAt(builder.Person, new Vector3(3, 0, 1)).Should().BeTrue();
        builder.Run(2);

        builder.Hands.GetHeld(builder.Person).IsNone.Should().BeTrue();
        Vector3.Distance(builder.Place, new Vector3(3, 0, 1)).Should().BeLessThan(0.1f);
        (builder.Props.GetFlags(builder.Prop) & PropFlags.Broken).Should().Be(PropFlags.None);
    }

    [Fact]
    public void AThrownPotFliesWhereItWasPointedAsFarAsTheArmCanAndBreaks()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Pot", new Vector3(0, 0, 0.8f)).Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Run(1);
        builder.Hands.Throw(builder.Person, new Vector3(0, 0, 6)).Should().BeTrue();
        builder.Run(3);

        (builder.Props.GetFlags(builder.Prop) & PropFlags.Broken).Should().Be(PropFlags.Broken);
        builder.Place.Z.Should().BeInRange(1.2f, 4);
        builder.Hands.GetHeld(builder.Person).IsNone.Should().BeTrue();
    }

    [Fact]
    public void AHeavyCrateIsDraggedAndNotLiftedAndWhatIsFarOrStillIsLeft()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("BigCrate", new Vector3(0, 0, 0.9f))
            .WithPreset("Table", new Vector3(3, 0, 0), "00000000000000c2").WithPreset("Mug", new Vector3(8, 0, 0), "00000000000000c3").Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeFalse();
        builder.Hands.CanDrag(builder.Find("00000000000000c2")).Should().BeFalse("it stands still");
        builder.Hands.PickUp(builder.Person, builder.Find("00000000000000c3")).Should().BeFalse("it is out of reach");
        builder.Do("[{ \"type\": \"dragProp\" }]", builder.Prop);

        builder.Walk(new Vector3(0, 0, -0.8f), 2);

        builder.Place.Z.Should().BeInRange(-1, -0.4f);
        builder.Place.Y.Should().BeApproximately(0, 0.05f);
        builder.Hands.GetHeld(builder.Person).Should().Be(builder.Prop);
        builder.Hands.PutDown(builder.Person).Should().BeTrue();
    }

    [Fact]
    public void WhatIsCarriedIsTurnedInTheHandsAndStaysSoWhereItIsPut()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Crate", new Vector3(0, 0, 0.9f)).Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Do("[{ \"type\": \"turnHeld\", \"degrees\": 45 }]", builder.Prop);
        builder.Run(1);
        float carried = builder.Yaw;
        builder.Hands.PutAt(builder.Person, new Vector3(0.3f, 0, 1.2f)).Should().BeTrue();
        builder.Run(2);

        carried.Should().BeApproximately(45, 2);
        builder.Yaw.Should().BeApproximately(45, 2);
    }

    [Fact]
    public void AHeavyThingSlowsWhoCarriesItUntilItIsPutDown()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Crate", new Vector3(0, 0, 0.9f)).WithWalker().Build();
        float free = builder.WalkFor(1);
        builder.Return();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        float laden = builder.WalkFor(1);
        builder.Hands.GetHeld(builder.Person).Should().Be(builder.Prop, "it follows one who turns at once");
        builder.Hands.PutDown(builder.Person);
        float after = builder.WalkFor(1);

        float share = 1 - (0.5f * builder.Props.GetMass(builder.Prop) / 25);
        laden.Should().BeApproximately(free * share, 0.05f);
        after.Should().BeApproximately(free, 0.05f);
    }

    [Fact]
    public void WhatIsTakenRightAfterTheLastThingWasLostSlowsAsMuch()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Crate", new Vector3(0, 0, 0.9f))
            .WithPreset("Crate", new Vector3(0, 0, -0.9f), "00000000000000c2").WithWalker().Build();
        float free = builder.WalkFor(1);
        builder.Return();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Run(0.5f);

        builder.Props.Holds.Release(builder.Person, Vector3.Zero);
        builder.Hands.PickUp(builder.Person, builder.Find("00000000000000c2")).Should().BeTrue();
        float laden = builder.WalkFor(1);

        laden.Should().BeLessThan(free * 0.9f);
    }

    [Fact]
    public void WhatStandsAtTheHeightOfTheEyesIsAsNearAsWhatStandsAtTheHips()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Mug", new Vector3(0, 1.9f, 1.4f))
            .WithPreset("Mug", new Vector3(0, 0.8f, -1.8f), "00000000000000c2").Build();

        builder.Hands.PickUp(builder.Person, builder.Find("00000000000000c2")).Should().BeFalse("it is too far");
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
    }

    [Fact]
    public void AnAimShowsTheWayOfTheThrowAndTheThrowFollowsIt()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Book", new Vector3(0, 0, 0.7f)).Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Run(1);
        Vector3 aim = new Vector3(0.5f, 0, 4);
        builder.Hands.Aim(builder.Person, aim);
        Vector3[] path = new Vector3[40];
        int places = builder.Hands.GetThrowPath(builder.Person, aim, path);
        builder.Do("[{ \"type\": \"throwAt\" }]", builder.Prop);
        float nearest = float.MaxValue;
        for (int i = 0; i < 90; i++)
        {
            builder.Run(1f / 60);
            nearest = MathF.Min(nearest, Vector3.Distance(builder.Place, path[places - 1]));
        }

        places.Should().BeInRange(6, 39);
        Vector3.Distance(path[places - 1], aim).Should().BeLessThan(0.1f);
        nearest.Should().BeLessThan(0.26f, "it comes down inside the ring that is drawn there");
        builder.Hands.TryGetAim(builder.Person, out _).Should().BeFalse("nothing is held");
    }

    [Fact]
    public void WhatCanBeCarriedDraggedOrPutDownIsAskedByRules()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Crate", new Vector3(0, 0, 0.9f))
            .WithPreset("BigCrate", new Vector3(3, 0, 0), "00000000000000c2").Build();
        Entity heavy = builder.Find("00000000000000c2");

        builder.Ask("{ \"type\": \"canHandle\" }", builder.Prop).Should().BeTrue();
        builder.Ask("{ \"type\": \"canHandle\", \"by\": \"drag\" }", builder.Prop).Should().BeFalse();
        builder.Ask("{ \"type\": \"canHandle\" }", heavy).Should().BeFalse();
        builder.Ask("{ \"type\": \"canHandle\", \"by\": \"drag\" }", heavy).Should().BeTrue();
        builder.Ask("{ \"type\": \"canHandle\", \"by\": \"throw\" }", builder.Prop).Should().BeFalse();
        builder.Hands.PickUp(builder.Person, builder.Prop);
        builder.Ask("{ \"type\": \"canHandle\" }", builder.Prop).Should().BeFalse("it is in hand");
        builder.Ask("{ \"type\": \"canHandle\", \"by\": \"throw\" }", builder.Prop).Should().BeTrue();
    }

    [Fact]
    public void ASaveKeepsWhatIsCarried()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Lantern", new Vector3(0, 0, 0.7f)).Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Hands.Turn(builder.Person, 1);
        builder.Run(1);
        builder.Save();
        builder.Hands.PutDown(builder.Person);
        builder.Run(1);

        builder.LoadSaved();
        builder.Run(0.5f);

        builder.Hands.GetHeld(builder.Person).Should().Be(builder.Prop);
        builder.Hands.GetTurn(builder.Person).Should().Be(1);
        builder.Place.Y.Should().BeApproximately(0.4f, 0.06f);
    }
}
