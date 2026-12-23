using Microsoft.Extensions.Logging;
using Straylight.Extensions.Acts.Files;
using Straylight.Framework;
using static Straylight.Extensions.Acts.Tests.ActTableTestsBuilder;

namespace Straylight.Extensions.Acts.Tests;

public sealed class ActFileTests
{
    [Fact]
    public void ReadsRolesThingsTheSpotAndAVersionsParts()
    {
        string act = "{ \"$note\": \"an embrace\", \"tag\": \"Act.Test\", \"patience\": 30, \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\", \"accepts\": \"Person\" }, { \"name\": \"Third\", \"from\": \"found\", \"accepts\": \"Person.Porter\", \"within\": 4, \"optional\": true, \"leave\": \"close\" } ], "
            + "\"things\": [ { \"name\": \"Crate\", \"from\": \"target\" } ], \"spot\": { \"at\": \"Other\", \"turnToPicture\": 45, \"follows\": \"Lead\" }, \"versions\": [ { \"name\": \"Usual\", \"level\": 0.6, \"meets\": { \"Back\": { \"at\": [0, 0.4], \"height\": 0.1, \"joint\": \"spine\", \"of\": [\"Other\"] } }, "
            + "\"marks\": { \"Lead\": { \"at\": [0.1, -0.3], \"facing\": 90, \"fit\": { \"limb\": \"Arm.Right\", \"meet\": \"Back\" } }, \"Other\": { \"stays\": true }, \"Third\": { \"at\": [1, 0] } }, "
            + "\"enter\": { \"cutUntil\": \"Closed\", \"lanes\": [ " + Play("Lead", "Give.slclip") + ", " + Events("Lead", "{ \"name\": \"Closed\", \"time\": 0.5 }") + " ] }" + Part("hold", Play("Lead", "Give.slclip")) + " } ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithAct(act).Build();

        ActFile file = builder.Extension.Library.Find(Act)!;

        file.People.Should().Be(3);
        file.Roles.Should().HaveCount(4);
        file.Roles[2].Leave.Should().Be(ActLeaveType.Close);
        file.Roles[2].From.Should().Be(ActSourceType.Found);
        file.Roles[3].IsThing.Should().BeTrue();
        file.Spot.At.Should().Be(1);
        file.Spot.Follows.Should().Be(0);
        ActVersion version = file.Versions.Should().ContainSingle().Subject;
        version.Level.Should().Be(0.6f);
        version.Marks[0].Facing.Should().BeApproximately(MathF.PI / 2, 1e-5f);
        version.Marks[0].FitLimb.Should().Be("Arm.Right");
        version.Marks[1].Stays.Should().BeTrue();
        version.Meets[0].Of.Should().Equal(1);
        version.Enter.Bindings.Should().HaveCount(5);
        version.Enter.File.CutUntil.Should().Be("Closed");
        version.Hold.Should().NotBeNull();
        version.Leave.Should().BeNull();
    }

    [Theory]
    [InlineData("\"Other\": { \"at\": [0, 0.5]", "\"Othr\": { \"at\": [0, 0.5]", "no mark for Other")]
    [InlineData("\"binding\": \"Other\"", "\"binding\": \"Nobody\"", "binds to Nobody")]
    [InlineData("\"enter\"", "\"entr\"", "no enter to begin with")]
    [InlineData("\"kind\": \"play\"", "\"kind\": \"dance\"", "dance")]
    public void AVersionThatMakesNoSenseIsLeftOutAndTold(string right, string wrong, string told)
    {
        string act = Pair().Replace(right, wrong);
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().AllowingProblems().WithAct(act).Build();

        ActFile? file = builder.Extension.Library.Find(Act);

        file.Should().BeNull("it has no other version");
        builder.ToldProblems().Should().Contain(told).And.Contain("the version Usual is left out");
    }

    [Fact]
    public void NoWrongValueStopsTheGame()
    {
        string act = "{ \"tag\": 5, \"roles\": [ { \"name\": \"Lead\", \"leave\": \"never\", \"optional\": \"yes\" }, { \"name\": \"Other\", \"from\": 3 }, 7, { \"name\": \"Lead\" } ], \"things\": {}, \"spot\": { \"at\": \"Moon\", \"turnToPicture\": -5 }, \"versions\": [ 3, { \"needs\": [ { \"need\": \"luck\" }, 4 ], \"marks\": 6, \"meets\": [], \"enter\": [] } ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().AllowingProblems().WithPerson(Ada, default, "Ada").WithPerson(Bram, new System.Numerics.Vector3(2, 0, 0), "Bram").WithAct(act).Build();

        int run = builder.Start();

        run.Should().Be(-1);
        builder.WasTold(ActEventType.Refused).Should().BeFalse("it is told with the next frame");
        builder.Run();
        builder.WasTold(ActEventType.Refused).Should().BeTrue();
        builder.ToldProblems().Should().Contain("Moon");
    }

    [Fact]
    public void TheCheckTellsWhatIsLikelyASlip()
    {
        string marks = ", \"Third\": { \"at\": [0.1, 0.5] }";
        string meets = ", \"meets\": { \"Hands\": {} }";
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }, { \"name\": \"Third\", \"from\": \"given\" } ], \"versions\": [ " + PairVersion("First", version: meets, marks: marks) + ", " + PairVersion("Second", marks: marks) + " ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().AllowingProblems().WithAct(act).Build();

        long problems = ContentCheck.Run(builder.Game);

        problems.Should().BeGreaterThan(0);
        string told = builder.ToldProblems();
        told.Should().Contain("no lane uses Third");
        told.Should().Contain("First asks for nothing, so none after it is ever chosen");
        told.Should().Contain("the meet Hands, which nobody reaches for");
        told.Should().Contain("Other and Third stand in one another");
    }
}
