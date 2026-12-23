using System.Numerics;
using Straylight.Extensions.Props;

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
    public void ASaveKeepsWhatIsCarried()
    {
        using HandsTestsBuilder builder = new HandsTestsBuilder().WithPreset("Lantern", new Vector3(0, 0, 0.7f)).Build();
        builder.Hands.PickUp(builder.Person, builder.Prop).Should().BeTrue();
        builder.Run(1);
        builder.Save();
        builder.Hands.PutDown(builder.Person);
        builder.Run(1);

        builder.LoadSaved();
        builder.Run(0.5f);

        builder.Hands.GetHeld(builder.Person).Should().Be(builder.Prop);
        builder.Place.Y.Should().BeApproximately(0.4f, 0.06f);
    }
}
