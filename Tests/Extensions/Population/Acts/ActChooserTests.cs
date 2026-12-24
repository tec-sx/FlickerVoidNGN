using System.Numerics;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Entities;
using static Straylight.Extensions.Acts.Tests.ActTableTestsBuilder;

namespace Straylight.Extensions.Acts.Tests;

public sealed class ActChooserTests
{
    [Fact]
    public void TheFirstVersionThatFitsPlays()
    {
        string wall = PairVersion("Wall", version: ", \"needs\": [ { \"type\": \"backed\", \"of\": \"Other\", \"to\": 1.4 } ]");
        string act = Versions(wall, PairVersion("Open"));
        using ActTableTestsBuilder open = Two().WithAct(act).Build();
        using ActTableTestsBuilder backed = Two().WithBox(new Vector3(0, 1, 1.4f), new Vector3(2, 1, 0.2f)).WithAct(act).Build();

        int first = open.Start();
        int second = backed.Start();

        open.Acts.GetVersion(first).Should().Be("Open");
        backed.Acts.GetVersion(second).Should().Be("Wall");
    }

    [Fact]
    public void AVersionAsksOfEachRoleWhatItIs()
    {
        string seated = PairVersion("Seated", version: ", \"when\": { \"Other\": [ { \"type\": \"hasTag\", \"tag\": \"Posture.Seated\" } ] }");
        using ActTableTestsBuilder builder = Two().WithAct(Versions(seated, PairVersion("Standing"))).Build();
        int standing = builder.Start();
        builder.Acts.GetVersion(standing).Should().Be("Standing");
        builder.Acts.End(standing);
        builder.Run();

        builder.Game.EntityTags.Grant(builder.Find(Bram), builder.Game.Tags.Get("Posture.Seated"));

        builder.Acts.GetVersion(builder.Start()).Should().Be("Seated");
    }

    [Fact]
    public void AMarkInsideSomethingOffTheGroundOrTooHighIsRefusedWithWhoHasNoRoom()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"spot\": { \"at\": \"Lead\" }, \"versions\": [ { \"name\": \"Usual\", \"marks\": { \"Lead\": { \"at\": [0, 0] }, \"Other\": { \"at\": [0, 1], \"facing\": 180 } }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip") + ", " + Play("Other", "Take.slclip") + " ] } } ] }";
        using ActTableTestsBuilder loose = Two(4).WithEntity("{ \"id\": \"0000000000000002\", \"name\": \"Barrel\", \"transform\": { \"position\": [0, 0.5, -1] }, \"rigidBody\": { \"kind\": \"kinematic\", \"shape\": { \"box\": [0.3, 0.5, 0.3] } } }").WithAct(act).Build();
        using ActTableTestsBuilder edge = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, 7.5f), "Ada").WithPerson(Bram, new Vector3(0, 0, 7.6f), "Bram").WithAct(act).Build();
        using ActTableTestsBuilder step = Two(4).WithBox(new Vector3(0, 0.2f, 1.5f), new Vector3(4, 0.2f, 3.2f)).WithAct(act).Build();

        loose.Refuse().Should().Be("Usual: no room for Bram.");
        edge.Refuse().Should().Be("Usual: no ground to stand on for Bram.");
        step.Refuse().Should().Be("Usual: the ground under Bram is 0.40 m off, wants at most 0.25.");
    }

    [Fact]
    public void TheSpotIsAsksWhereSomebodyStandsAndHowTallTheyAre()
    {
        string behind = PairVersion("Behind", version: ", \"needs\": [ { \"type\": \"side\", \"of\": \"Lead\", \"against\": \"Other\", \"at\": \"behind\" } ]");
        string child = PairVersion("Child", version: ", \"needs\": [ { \"type\": \"heights\", \"of\": \"Other\", \"against\": \"Lead\", \"from\": -1.2, \"to\": -0.3 } ]");
        string near = PairVersion("Near", version: ", \"needs\": [ { \"type\": \"distance\", \"of\": \"Lead\", \"against\": \"Other\", \"to\": 3 } ]");
        string act = Versions(behind, child, near);
        using ActTableTestsBuilder small = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -1), "Ada").WithPerson(Bram, new Vector3(0, 0, 1), "Bram", scale: 0.6f, yaw: 180).WithAct(act).Build();
        using ActTableTestsBuilder away = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -1), "Ada").WithPerson(Bram, new Vector3(0, 0, 1), "Bram").WithAct(act).Build();
        using ActTableTestsBuilder near2 = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -1), "Ada").WithPerson(Bram, new Vector3(0, 0, 1), "Bram", yaw: 180).WithAct(act).Build();
        using ActTableTestsBuilder far = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -4), "Ada").WithPerson(Bram, new Vector3(0, 0, 1), "Bram", yaw: 180).WithAct(act).Build();

        small.Acts.GetVersion(small.Start()).Should().Be("Child");
        away.Acts.GetVersion(away.Start()).Should().Be("Behind");
        near2.Acts.GetVersion(near2.Start()).Should().Be("Near");
        far.Start().Should().Be(-1);
    }

    [Fact]
    public void ARefusalSaysWhatWasMeasuredAndWhatIsWanted()
    {
        string near = PairVersion("Near", version: ", \"needs\": [ { \"type\": \"distance\", \"of\": \"Lead\", \"against\": \"Other\", \"to\": 1.5 } ]");
        string child = PairVersion("Child", version: ", \"needs\": [ { \"type\": \"heights\", \"of\": \"Other\", \"against\": \"Lead\", \"from\": -0.9, \"to\": -0.3 } ]");
        string seated = PairVersion("Seated", version: ", \"when\": { \"Other\": [ { \"type\": \"hasTag\", \"tag\": \"Posture.Seated\" } ] }");
        using ActTableTestsBuilder far = Two().WithAct(Versions(near)).Build();
        using ActTableTestsBuilder tall = Two().WithAct(Versions(child)).Build();
        using ActTableTestsBuilder standing = Two().WithAct(Versions(seated)).Build();

        far.Refuse().Should().Be("Near: Ada is 3.00 m away, wants at most 1.50.");
        tall.Refuse().Should().Be("Child: Bram is 0.00 m taller, wants -0.90 to -0.30.");
        standing.Refuse().Should().Be("Seated: Bram is not Posture.Seated.");
    }

    [Fact]
    public void EveryMarkIsTheSpotsTurnedAndMovedByItsOffset()
    {
        ActLayout layout = new ActLayout();
        layout.SetMark(0, new Vector3(1, 0, 2), 0.5f);
        layout.SetMeet(0, new Vector3(0.2f, 1.3f, 0));
        layout.Spot = new Vector3(3, 1, 4);
        layout.Yaw = MathF.PI / 2;

        // Looking along X, ahead is X and right is Z.
        Vector3.Distance(layout.GetMark(0), new Vector3(5, 1, 5)).Should().BeLessThan(1e-4f);
        Vector3.Distance(layout.GetMeet(0), new Vector3(3, 2.3f, 4.2f)).Should().BeLessThan(1e-4f);
        layout.GetFacing(0).Should().BeApproximately((MathF.PI / 2) + 0.5f, 1e-5f);
        layout.SetMarkAt(1, layout.GetMark(0), layout.GetFacing(0));
        Vector3.Distance(layout.GetOffset(1), layout.GetOffset(0)).Should().BeLessThan(1e-4f);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ARingLaysThoseWhoAreThereEvenlyFacingIn(int people)
    {
        string[] names = new string[] { "Lead", "Other", "Third", "Fourth" };
        string[] ids = new string[] { Ada, Bram, Cato, Daan };
        using ActTableTestsBuilder builder = Two().WithPerson(Cato, new Vector3(3, 0, 0), "Cato").WithPerson(Daan, new Vector3(-3, 0, 0), "Daan").WithAct(Ring()).Build();
        Dictionary<string, Entity> given = new Dictionary<string, Entity>();
        for (int i = 2; i < people; i++)
        {
            given[names[i]] = builder.Find(ids[i]);
        }

        int run = builder.Start(given: given);
        builder.RunTo(run, ActStateType.Hold);

        AssertRing(builder, ids, people);
        if (people == 4)
        {
            builder.Acts.Leave(builder.Find(Cato)).Should().BeTrue();
            builder.Run(5);
            AssertRing(builder, new string[] { Ada, Bram, Daan }, 3);
        }
    }

    [Fact]
    public void AMarkIsFittedToHowFarTheBodyReachesAndAMeetToHowTallBothAre()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"spot\": { \"at\": \"between\" }, \"versions\": [ { \"name\": \"Usual\", \"meets\": { \"Hands\": { \"joint\": \"arm_r\", \"of\": [\"Lead\", \"Other\"] } }, "
            + "\"marks\": { \"Lead\": { \"at\": [0, -0.5], \"fit\": { \"limb\": \"Arm.Right\", \"meet\": \"Hands\" } }, \"Other\": { \"at\": [0, 0.5], \"facing\": 180, \"fit\": { \"limb\": \"Arm.Right\", \"meet\": \"Hands\" } } }, \"enter\": { \"lanes\": [ "
            + Play("Lead", "Give.slclip") + ", " + Play("Other", "Take.slclip") + " ] } } ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -2), "Ada", scale: 0.85f).WithPerson(Bram, new Vector3(0, 0, 2), "Bram", scale: 1.15f).WithAct(act).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Enter);

        Vector3 spot = builder.Game.Transforms.GetWorldPosition(builder.Acts.GetSpot(run));
        float small = Vector3.Distance(builder.Place(Ada), spot);
        float tall = Vector3.Distance(builder.Place(Bram), spot);

        small.Should().BeLessThan(tall);
        ActRun found = builder.Acts.Runs[0];
        found.Layout.GetMeet(0).Y.Should().BeApproximately(1.5f, 0.01f, "half way between arms at 1.275 and 1.725 m");
        small.Should().BeInRange(0.2f, 0.85f * 0.8f);
        tall.Should().BeInRange(0.3f, 1.15f * 0.8f);
    }

    [Fact]
    public void SomebodyIsFoundForARoleNearestFirstButNoneWhoIsInAnAct()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\", \"from\": \"found\", \"accepts\": \"Person.Porter\", \"within\": 12 } ], \"versions\": [ " + PairVersion("Usual") + " ] }";
        string porter = ", \"tags\": [\"Person.Porter\"]";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -3), "Ada").WithPerson(Daan, new Vector3(-4, 0, -3), "Daan")
            .WithPerson(Bram, new Vector3(2, 0, -3), "Bram", porter).WithPerson(Cato, new Vector3(4, 0, 0), "Cato", porter).WithAct(act).Build();

        int first = builder.Start(Ada, Daan);
        int second = builder.Start(Daan, Ada);

        builder.Acts.GetCast(first)[1].Should().Be(builder.Find(Bram));
        builder.Acts.GetCast(second)[1].Should().Be(builder.Find(Cato));
    }

    private static string Ring()
    {
        string all = "\"Lead\", \"Other\", \"Third\", \"Fourth\"";
        return "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }, { \"name\": \"Third\", \"from\": \"given\", \"optional\": true, \"leave\": \"close\" }, { \"name\": \"Fourth\", \"from\": \"given\", \"optional\": true, \"leave\": \"close\" } ], \"versions\": [ "
            + "{ \"name\": \"Round\", \"ring\": { \"radius\": 1.2, \"roles\": [" + all + "] }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip", 0.3f) + " ] }" + Part("hold", Play("Lead", "Give.slclip", 0.5f)) + " } ] }";
    }

    private static void AssertRing(ActTableTestsBuilder builder, string[] ids, int people)
    {
        Vector3 middle = Vector3.Zero;
        for (int i = 0; i < people; i++)
        {
            middle += builder.Place(ids[i]) / people;
        }

        float side = 2 * 1.2f * MathF.Sin(MathF.PI / people);
        for (int i = 0; i < people; i++)
        {
            Vector3 place = builder.Place(ids[i]);
            Vector3.Distance(place, middle).Should().BeApproximately(1.2f, 0.03f);
            Vector3.Distance(place, builder.Place(ids[(i + 1) % people])).Should().BeApproximately(side, 0.05f);
            Vector3.Dot(builder.Ahead(ids[i]), Vector3.Normalize(middle - place)).Should().BeGreaterThan(0.99f);
        }
    }

    private static string Versions(params string[] versions)
    {
        return "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"versions\": [ " + string.Join(", ", versions) + " ] }";
    }

    private static ActTableTestsBuilder Two(float far = 1)
    {
        return new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -2), "Ada").WithPerson(Bram, new Vector3(0, 0, far), "Bram");
    }
}
