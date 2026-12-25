using System.Numerics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Animation.Timelines;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using static Straylight.Extensions.Acts.Tests.ActTableTestsBuilder;

namespace Straylight.Extensions.Acts.Tests;

public sealed class ActTableTests
{
    private const string Lasting = ", \"hold\": { \"lanes\": [ { \"binding\": \"Lead\", \"kind\": \"play\", \"scope\": \"FullBody\", \"clips\": [ { \"type\": \"play\", \"plays\": \"Give.slclip\", \"start\": 0, \"length\": 0.5 } ] }, { \"binding\": \"Other\", \"kind\": \"play\", \"scope\": \"FullBody\", \"clips\": [ { \"type\": \"play\", \"plays\": \"Take.slclip\", \"start\": 0, \"length\": 0.5 } ] } ] }, \"leave\": { \"lanes\": [ { \"binding\": \"Lead\", \"kind\": \"play\", \"scope\": \"FullBody\", \"clips\": [ { \"type\": \"play\", \"plays\": \"Give.slclip\", \"start\": 0, \"length\": 0.5 } ] } ] }";

    [Fact]
    public void BothWalkToTheirMarksTurnToEachOtherAndPlayInStepOnceTheLastIsThere()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair()).Build();
        int run = builder.Start();
        builder.Run(1);
        builder.Playing().Should().BeEmpty("nobody plays before the last has arrived");
        builder.Has(Ada, ActsExtension.Engaged).Should().BeTrue();

        builder.RunTo(run, ActStateType.Enter);
        builder.Run();

        Vector3.Distance(builder.Place(Ada), builder.Place(Bram)).Should().BeApproximately(1, 0.02f);
        Vector3 toBram = Vector3.Normalize(builder.Place(Bram) - builder.Place(Ada));
        Vector3.Dot(builder.Ahead(Ada), toBram).Should().BeGreaterThan(0.999f);
        Vector3.Dot(builder.Ahead(Bram), toBram).Should().BeLessThan(-0.999f);
        TimelinePlay play = builder.Game.Animation.Timelines.Find(builder.Find(Ada))!;
        play.Entities[1].Should().Be(builder.Find(Bram));
        builder.Run(1.2f);
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.WasTold(ActEventType.Ended).Should().BeTrue();
        builder.Has(Bram, ActsExtension.Engaged).Should().BeFalse();
        builder.Movers.GetState(builder.Find(Bram)).Should().Be(MoverStateType.Idle);
    }

    [Fact]
    public void NobodyIsEverMovedByAJump()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair()).Build();
        builder.Start();
        Vector3 ada = builder.Place(Ada);
        Vector3 bram = builder.Place(Bram);
        float most = 0;
        for (int i = 0; i < 400; i++)
        {
            builder.Run();
            most = MathF.Max(most, Vector3.Distance(ada, builder.Place(Ada)));
            most = MathF.Max(most, Vector3.Distance(bram, builder.Place(Bram)));
            ada = builder.Place(Ada);
            bram = builder.Place(Bram);
        }

        builder.WasTold(ActEventType.Ended).Should().BeTrue();
        most.Should().BeLessThan(1.5f * FrameSeconds * 1.2f, "they walk at 1.5 m a second");
    }

    [Fact]
    public void WaitsForAsLongAsTheLastTakes()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair()).Build();
        int run = builder.Start();
        MoverDescription slow = MoverDescription.Of(0.01f);
        builder.Movers.Remove(builder.Find(Bram));
        builder.Movers.Add(builder.Find(Bram), in slow);

        builder.Run(60);

        builder.Acts.GetState(run).Should().Be(ActStateType.Approach);
        builder.Playing().Should().BeEmpty();
    }

    [Fact]
    public void ThePlayerWhoWalksAwayBeforeItBeginsCallsItOff()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair()).Build();
        builder.Game.Player = builder.Find(Ada);
        int run = builder.Start();
        builder.Run(0.5f);

        builder.Movers.MoveTo(builder.Find(Ada), new Vector3(-5, 0, -5), false);
        builder.Run(0.1f);

        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.WasTold(ActEventType.Withdrawn).Should().BeTrue();
        builder.WasTold(ActEventType.Started).Should().BeFalse();
        builder.Has(Ada, ActsExtension.Engaged).Should().BeFalse();
        builder.Has(Bram, ActsExtension.Engaged).Should().BeFalse();
        builder.Run(8);
        Vector3.Distance(builder.Place(Ada), new Vector3(-5, 0, -5)).Should().BeLessThan(0.2f, "the click still counts");
    }

    [Fact]
    public void WhatSomebodysOwnMindTellsThemWaitsUntilItIsOver()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair()).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Enter);

        builder.Movers.MoveTo(builder.Find(Bram), new Vector3(5, 0, 5), false);
        builder.Run(0.5f);
        bool plays = builder.Acts.GetState(run) == ActStateType.Enter;
        builder.Run(8);

        plays.Should().BeTrue();
        Vector3.Distance(builder.Place(Bram), new Vector3(5, 0, 5)).Should().BeLessThan(0.2f);
    }

    [Fact]
    public void ACutBeforeItCannotBeTurnedBackLeavesEverybodyWhereTheyStandAndAfterItPlaysOn()
    {
        string enter = Play("Lead", "Give.slclip") + ", " + Play("Other", "Take.slclip") + ", " + Events("Lead", "{ \"name\": \"Given\", \"time\": 0.5 }");
        string act = Pair(enter).Replace("\"enter\": {", "\"enter\": { \"cutUntil\": \"Given\",");
        using ActTableTestsBuilder builder = Two().WithAct(act).Build();
        int first = builder.Start();
        builder.RunTo(first, ActStateType.Enter);
        builder.Run(0.2f);
        Vector3 ada = builder.Place(Ada);
        builder.Acts.End(first);
        ActStateType cut = builder.Acts.GetState(first);
        builder.Run();
        string playing = builder.Playing();
        int second = builder.Start();
        builder.RunTo(second, ActStateType.Enter);
        builder.Run(0.7f);
        builder.Acts.End(second);

        cut.Should().Be(ActStateType.None);
        playing.Should().BeEmpty();
        Vector3.Distance(ada, builder.Place(Ada)).Should().BeLessThan(0.01f);
        builder.WasTold(ActEventType.Cut).Should().BeTrue();
        builder.Acts.GetState(second).Should().Be(ActStateType.Enter, "what was given is given");
        builder.Run(0.5f);
        builder.WasTold(ActEventType.Ended).Should().BeTrue();
    }

    [Fact]
    public void WhoIsInAnActIsInNoOther()
    {
        using ActTableTestsBuilder builder = Two().WithPerson(Cato, new Vector3(3, 0, 0), "Cato").WithAct(Pair()).Build();
        builder.Start();

        builder.Start(Cato, Bram).Should().Be(-1);
        builder.Refuse(Cato, Bram).Should().Be("Bram is in an act already.");
    }

    [Fact]
    public void ALastingActGoesRoundUntilItIsEndedAndThenPlaysItsLeave()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair(version: Lasting)).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Hold);
        builder.Run(10);
        builder.Acts.GetState(run).Should().Be(ActStateType.Hold);
        builder.Playing().Should().EndWith("/hold");

        builder.Acts.End(run);
        builder.RunTo(run, ActStateType.Leave);

        builder.Playing().Should().EndWith("/leave");
        builder.Run(0.6f);
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.WasTold(ActEventType.Ended).Should().BeTrue();
    }

    [Fact]
    public void WhoIsDestroyedEndsTheActForAllUnlessTheOthersCarryOn()
    {
        string third = ", { \"name\": \"Third\", \"from\": \"given\", \"optional\": true, \"leave\": \"carryOn\" }";
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }" + third + " ], \"versions\": [ " + PairVersion("Usual", version: Lasting, marks: ", \"Third\": { \"at\": [0.8, 0], \"facing\": -90 }") + " ] }";
        using ActTableTestsBuilder builder = Two().WithPerson(Cato, new Vector3(3, 0, 0), "Cato").WithAct(act).Build();
        Dictionary<string, Entity> given = new Dictionary<string, Entity> { ["Third"] = builder.Find(Cato) };
        int run = builder.Start(given: given);
        builder.RunTo(run, ActStateType.Hold);

        builder.Game.Entities.Destroy(builder.Find(Cato));
        builder.Run(1);
        ActStateType without = builder.Acts.GetState(run);
        builder.Game.Entities.Destroy(builder.Find(Bram));
        builder.Run(3);

        without.Should().Be(ActStateType.Hold);
        builder.WasTold(ActEventType.Left).Should().BeTrue();
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.Playing().Should().BeEmpty();
        builder.Has(Ada, ActsExtension.Engaged).Should().BeFalse();
    }

    [Fact]
    public void ALedPersonKeepsBesideWhoLeadsWithoutBeingPulledFasterThanTheyWalk()
    {
        using ActTableTestsBuilder builder = Two().WithAct(LeadAlong()).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Hold);
        builder.Movers.MoveTo(builder.Find(Ada), new Vector3(4, 0, 5), false);
        Vector3 bram = builder.Place(Bram);
        float fastest = 0;
        for (int i = 0; i < 420; i++)
        {
            builder.Run();
            fastest = MathF.Max(fastest, Vector3.Distance(bram, builder.Place(Bram)));
            bram = builder.Place(Bram);
        }

        Vector3.Distance(builder.Place(Ada), new Vector3(4, 0, 5)).Should().BeLessThan(0.2f);
        Vector3.Distance(builder.Place(Ada), builder.Place(Bram)).Should().BeApproximately(0.6f, 0.05f);
        fastest.Should().BeLessThan(1.5f * 1.8f * FrameSeconds);
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(builder.Acts.GetSpot(run)), builder.Place(Ada)).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void AThirdJoinsWhereItComesRoundAndLeavesAgain()
    {
        using ActTableTestsBuilder builder = Two().WithPerson(Cato, new Vector3(3, 0, 0), "Cato").WithAct(LeadAlong()).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Hold);

        builder.Acts.Join(run, "Third", builder.Find(Cato)).Should().BeTrue();
        builder.Run(5);
        TimelinePlay play = builder.Game.Animation.Timelines.Find(builder.Find(Ada))!;
        Entity third = play.Entities[2];
        float apart = Vector3.Distance(builder.Place(Ada), builder.Place(Cato));
        builder.Acts.Leave(builder.Find(Cato)).Should().BeTrue();
        builder.Run(1);

        third.Should().Be(builder.Find(Cato));
        apart.Should().BeApproximately(0.6f, 0.03f);
        builder.WasTold(ActEventType.Joined).Should().BeTrue();
        builder.WasTold(ActEventType.Left).Should().BeTrue();
        builder.Acts.GetState(run).Should().Be(ActStateType.Hold);
        builder.Has(Cato, ActsExtension.Engaged).Should().BeFalse();
    }

    [Theory]
    [InlineData(ActStateType.Approach)]
    [InlineData(ActStateType.Enter)]
    [InlineData(ActStateType.Hold)]
    [InlineData(ActStateType.Leave)]
    public void ASaveLaysAnActBackAndItEndsAsItWould(ActStateType state)
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair(version: Lasting)).Build();
        int run = builder.Start();
        if (state == ActStateType.Leave)
        {
            builder.RunTo(run, ActStateType.Hold);
            builder.Acts.End(run);
        }

        builder.RunTo(run, state);
        builder.Run(0.2f);
        builder.Save();
        Vector3 ada = builder.Place(Ada);
        builder.Acts.End(run);
        builder.Run(3);

        builder.LoadSaved();

        int again;
        builder.Acts.TryFindRun(builder.Find(Ada), out again, out _).Should().BeTrue();
        builder.Acts.GetState(again).Should().Be(state);
        Vector3.Distance(ada, builder.Place(Ada)).Should().BeLessThan(0.06f);
        builder.Has(Bram, ActsExtension.Engaged).Should().BeTrue();
        if (state != ActStateType.Leave)
        {
            builder.RunTo(again, ActStateType.Hold);
            builder.Acts.End(again);
        }

        builder.Run(3);
        builder.Acts.GetState(again).Should().Be(ActStateType.None);
        builder.Movers.GetState(builder.Find(Bram)).Should().Be(MoverStateType.Idle);
    }

    [Fact]
    public void RulesStartItAskOfItAndEndIt()
    {
        using ActTableTestsBuilder builder = Two().WithAct(Pair(version: Lasting)).Build();
        bool could = builder.Ask("{ \"type\": \"canAct\", \"act\": \"" + Act + "\" }", Ada, Bram);
        builder.Do("{ \"type\": \"startAct\", \"act\": \"" + Act + "\" }", Ada, Bram);
        int run;
        builder.Acts.TryFindRun(builder.Find(Bram), out run, out _).Should().BeTrue();
        builder.RunTo(run, ActStateType.Hold);
        bool holds = builder.Ask("{ \"type\": \"inAct\", \"act\": \"" + Act + "\", \"state\": \"hold\", \"on\": \"target\" }", Ada, Bram);
        bool can = builder.Ask("{ \"type\": \"canAct\", \"act\": \"" + Act + "\" }", Ada, Bram);
        builder.Do("{ \"type\": \"endAct\", \"on\": \"target\" }", Ada, Bram);
        builder.Run(2);

        could.Should().BeTrue();
        holds.Should().BeTrue();
        can.Should().BeFalse();
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
    }

    [Fact]
    public void CanActSaysWhatIsLackingUnlessTheFileSaysItsOwn()
    {
        using ActTableTestsBuilder builder = Two().WithPerson(Cato, new Vector3(4, 0, 0), "Cato").WithAct(Pair(version: Lasting)).Build();
        builder.AskWhy("{ \"type\": \"canAct\", \"act\": \"" + Act + "\" }", Ada, Bram).Should().Be("Not now", "nothing is lacking and nobody asks");
        builder.Start(Bram, Cato);

        builder.AskWhy("{ \"type\": \"canAct\", \"act\": \"" + Act + "\" }", Ada, Bram).Should().Be("Busy already");
        builder.AskWhy("{ \"type\": \"canAct\", \"act\": \"" + Act + "\", \"failureText\": { \"key\": \"Test.Later\", \"text\": \"Later\" } }", Ada, Bram).Should().Be("Later");
    }

    [Fact]
    public void WhoWaitsLooksAtWhoIsComingUntilItBegins()
    {
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -0.5f), "Ada").WithPerson(Bram, new Vector3(0, 0, 5), "Bram")
            .WithAct("{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"spot\": { \"at\": \"Lead\" }, \"versions\": [ " + PairVersion("Usual") + " ] }").Build();
        int run = builder.Start();
        builder.Run(1.5f);
        ActStateType state = builder.Acts.GetState(run);
        Vector3 look;
        bool looks = builder.TryGetLook(Ada, out look);
        Vector3 bram = builder.Place(Bram);
        bool looksBack = builder.TryGetLook(Bram, out _);
        builder.RunTo(run, ActStateType.Enter);
        builder.Run();

        state.Should().Be(ActStateType.Approach);
        looks.Should().BeTrue();
        look.X.Should().BeApproximately(bram.X, 0.1f, "she looks ahead from where she stands");
        look.Z.Should().BeApproximately(bram.Z + 0.5f, 0.1f);
        look.Y.Should().BeGreaterThan(bram.Y);
        looksBack.Should().BeFalse("who walks looks where they go");
        builder.TryGetLook(Ada, out _).Should().BeFalse("the act says where they look now");
    }

    [Fact]
    public void WhomTheSpotFollowsWalksAtThePaceOfTheSlowest()
    {
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, 0), "Ada").WithPerson(Bram, new Vector3(-0.6f, 0, 0), "Bram", speed: 0.75f).WithAct(LeadAlong()).Build();
        int run = builder.Start();
        builder.RunTo(run, ActStateType.Hold);
        builder.Movers.MoveTo(builder.Find(Ada), new Vector3(0, 0, 6), false);
        builder.Run(2);
        float together = builder.Movers.GetSpeed(builder.Find(Ada));
        builder.Acts.End(run);
        builder.Run(2);
        float alone = builder.Movers.GetSpeed(builder.Find(Ada));

        together.Should().BeApproximately(0.75f, 0.05f);
        alone.Should().BeApproximately(1.5f, 0.05f);
    }

    [Fact]
    public void AThingTakenAwayMeanwhileEndsNothing()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"things\": [ { \"name\": \"Crate\" } ], \"versions\": [ " + PairVersion("Usual", version: Lasting) + " ] }";
        using ActTableTestsBuilder builder = Two().WithBox(new Vector3(3, 0.3f, 0), new Vector3(0.3f, 0.3f, 0.3f), Crate).WithAct(act).Build();
        Dictionary<string, Entity> given = new Dictionary<string, Entity> { ["Crate"] = builder.Find(Crate) };
        int run = builder.Start(given: given);
        builder.RunTo(run, ActStateType.Hold);

        builder.Game.Entities.Destroy(builder.Find(Crate));
        builder.Run(2);

        builder.Acts.GetState(run).Should().Be(ActStateType.Hold);
    }

    [Fact]
    public void AThingIsMovedByItsWarpAndGoesBackWhenItIsCutBeforeItsUse()
    {
        string warp = "{ \"binding\": \"Crate\", \"kind\": \"warp\", \"clips\": [ { \"type\": \"warp\", \"start\": 0, \"length\": 0.5, \"target\": { \"binding\": \"Spot\", \"place\": \"Up\" } } ] }";
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"things\": [ { \"name\": \"Crate\" } ], \"versions\": [ "
            + PairVersion("Usual", Play("Lead", "Give.slclip") + ", " + warp, ", \"meets\": { \"Up\": { \"height\": 1 } }") + " ] }";
        string crate = "{ \"id\": \"" + Crate + "\", \"name\": \"Crate\", \"transform\": { \"position\": [0, 0.2, 0] } }";
        using ActTableTestsBuilder builder = Two().WithEntity(crate).WithAct(act).Build();
        int run = builder.Start(given: new Dictionary<string, Entity> { ["Crate"] = builder.Find(Crate) });
        builder.RunTo(run, ActStateType.Enter);
        builder.Run(0.6f);
        float up = builder.Place(Crate).Y;

        builder.Acts.End(run);

        up.Should().BeApproximately(1, 0.01f);
        builder.Place(Crate).Y.Should().BeApproximately(0.2f, 1e-3f);
    }

    [Fact]
    public void FourActsAllocateNothingInAFrame()
    {
        ActTableTestsBuilder made = new ActTableTestsBuilder().WithAct(Pair(version: Lasting));
        for (int i = 0; i < 8; i++)
        {
            Vector3 place = new Vector3(((i / 2) * 3) - 4.5f, 0, ((i % 2) * 2) - 1);
            made.WithPerson("00000000000000b" + i, place);
        }

        using ActTableTestsBuilder builder = made.Build();
        int[] runs = new int[4];
        for (int i = 0; i < runs.Length; i++)
        {
            runs[i] = builder.Start("00000000000000b" + (i * 2), "00000000000000b" + ((i * 2) + 1));
        }

        for (int i = 0; i < runs.Length; i++)
        {
            builder.RunTo(runs[i], ActStateType.Hold);
        }

        for (int i = 0; i < 100; i++)
        {
            builder.Frame();
        }

        long least = long.MaxValue;
        for (int turn = 0; turn < 5; turn++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 40; i++)
            {
                builder.Extension.Acts.Update(0);
            }

            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        least.Should().Be(0);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PeopleLiftAPropBetweenThemWalkWithItAndPutItDownAsItWas(int people)
    {
        using ActTableTestsBuilder builder = Porters().Build();
        Dictionary<string, Entity> given = Give(builder, people);
        int run = builder.Start(given: given);
        builder.RunTo(run, ActStateType.Hold);
        builder.Run(0.5f);
        Vector3 lifted = builder.Place(Crate);
        bool isHeld = builder.Props.Holds.IsHeld(builder.Find(Crate));

        builder.Movers.MoveTo(builder.Find(Ada), new Vector3(-0.5f, 0, 5), false);
        float lowest = 1;
        float farthest = 0;
        for (int i = 0; i < 210; i++)
        {
            builder.Run();
            Vector3 place = builder.Place(Crate);
            lowest = MathF.Min(lowest, place.Y);
            farthest = MathF.Max(farthest, MathF.Abs(Vector3.Distance(place with { Y = 0 }, builder.Place(Ada)) - 0.5f));
        }

        Vector3 carried = builder.Place(Crate);
        builder.Acts.End(run);
        builder.Run(4);

        isHeld.Should().BeTrue("the act holds it as anything carried is held");
        lifted.Y.Should().BeApproximately(0.6f, 0.03f);
        lowest.Should().BeGreaterThan(0.5f);
        farthest.Should().BeLessThan(0.2f, "it goes with who leads");
        carried.Z.Should().BeGreaterThan(4);
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.Place(Crate).Y.Should().BeApproximately(0, 0.02f);
        builder.Props.Holds.IsHeld(builder.Find(Crate)).Should().BeFalse();
        builder.Game.Physics.GetVelocity(builder.Find(Crate)).Length().Should().BeLessThan(0.05f);
    }

    [Fact]
    public void BesideAWallTheSpotIsTurnedAQuarterAndTheCrateKeepsItsWay()
    {
        using ActTableTestsBuilder stiff = Porters().WithBox(new Vector3(0.7f, 1, 0), new Vector3(0.1f, 1, 0.7f)).Build();
        using ActTableTestsBuilder builder = Porters(spot: ", \"turns\": true").WithBox(new Vector3(0.7f, 1, 0), new Vector3(0.1f, 1, 0.7f)).Build();
        string refused = stiff.Refuse(given: Give(stiff, 2));
        int run = builder.Start(given: Give(builder, 2));
        builder.RunTo(run, ActStateType.Hold);
        builder.Run(0.5f);
        Vector3 ada = builder.Place(Ada);
        Vector3 bram = builder.Place(Bram);
        float lifted = MathF.Abs(builder.Game.Transforms.GetWorldRotation(builder.Find(Crate)).W);
        builder.Acts.End(run);
        builder.Run(4);
        float down = MathF.Abs(builder.Game.Transforms.GetWorldRotation(builder.Find(Crate)).W);

        refused.Should().EndWith("for Bram.");
        MathF.Abs(ada.Z).Should().BeApproximately(0.5f, 0.05f, "they stand before and behind it");
        (ada.Z + bram.Z).Should().BeApproximately(0, 0.05f);
        ada.X.Should().BeApproximately(0, 0.05f);
        lifted.Should().BeGreaterThan(0.999f);
        down.Should().BeGreaterThan(0.999f);
    }

    [Fact]
    public void WhoComesFromTheOtherSideWalksRoundTheCrateWhichIsHeldWhereItLies()
    {
        using ActTableTestsBuilder builder = Porters(ada: new Vector3(3, 0, 0)).Build();
        int run = builder.Start(given: Give(builder, 2));
        bool isHeld = builder.Props.Holds.IsHeld(builder.Find(Crate));
        float nearest = 10;
        for (int i = 0; i < 600 && builder.Acts.GetState(run) == ActStateType.Approach; i++)
        {
            builder.Run();
            nearest = MathF.Min(nearest, builder.Place(Ada).Length());
        }

        isHeld.Should().BeTrue("nobody can push it from under the marks");
        builder.Acts.GetState(run).Should().Be(ActStateType.Enter);
        builder.Place(Ada).X.Should().BeApproximately(-0.5f, 0.05f);
        nearest.Should().BeGreaterThan(0.38f, "nobody walks through it");
        builder.Place(Crate).Length().Should().BeLessThan(0.02f);
    }

    [Fact]
    public void AToolStandsTheCastOnTheirMarksAndPlaysThePartsToAnyTimeForwardAndBack()
    {
        using ActTableTestsBuilder builder = Porters().Build();
        ActFile file = builder.Extension.Library.Find(ActTableTestsBuilder.Act)!;
        Entity[] cast = new Entity[] { builder.Find(Ada), builder.Find(Bram), Entity.None, Entity.None, builder.Find(Crate) };
        ActRehearsal rehearsal = builder.Acts.Rehearsal;

        bool isShown = rehearsal.Show(file, 0, cast, ReadOnlySpan<Entity>.Empty);
        Vector3 stands = builder.Place(Ada);
        rehearsal.PlayTo(ActStateType.Enter, 1.2f);
        float lifted = builder.Place(Crate).Y;
        builder.Run(0.5f);
        float after = builder.Place(Crate).Y;
        rehearsal.PlayTo(ActStateType.Leave, 1.1f);
        float down = builder.Place(Crate).Y;
        rehearsal.PlayTo(ActStateType.Hold, 0.4f);
        float held = builder.Place(Crate).Y;
        rehearsal.PlayTo(ActStateType.Hold, 0.1f);
        float round = builder.Place(Crate).Y;
        rehearsal.PlayTo(ActStateType.Enter, 0.1f);
        float back = builder.Place(Crate).Y;
        ActRefusal[] why = new ActRefusal[1];
        rehearsal.Ask(why);
        rehearsal.End();

        isShown.Should().BeTrue();
        Vector3.Distance(stands, new Vector3(-0.5f, 0, 0)).Should().BeLessThan(0.001f, "nobody walks there");
        lifted.Should().BeApproximately(0.6f, 0.01f);
        after.Should().BeApproximately(lifted, 0.01f, "it does not go on by itself");
        down.Should().BeApproximately(0, 0.01f, "the last part puts down what the first one lifted");
        held.Should().BeApproximately(0.6f, 0.001f);
        round.Should().BeApproximately(0.6f, 0.001f);
        back.Should().BeApproximately(0, 0.001f);
        why[0].Type.Should().Be(ActRefusalType.None);
        builder.Acts.TryFindRun(builder.Find(Ada), out _, out _).Should().BeFalse();
    }

    [Fact]
    public void ASecondCastPlaysTheSameBesideTheFirstOnTheMarksThatFitIt()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"versions\": [ { \"name\": \"Usual\", \"marks\": { \"Lead\": { \"at\": [0, -0.4] }, \"Other\": { \"at\": [0, 0.4], \"facing\": 180 } }, "
            + "\"meets\": { \"Hands\": { \"joint\": \"upperarm_r\", \"of\": [\"Other\"] } }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip") + " ] } } ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -2), "Ada").WithPerson(Bram, new Vector3(0, 0, 2), "Bram")
            .WithPerson(Cato, new Vector3(2, 0, -2), "Cato").WithPerson(Daan, new Vector3(2, 0, 2), "Daan", scale: 0.85f).WithAct(act).Build();
        ActFile file = builder.Extension.Library.Find(ActTableTestsBuilder.Act)!;
        ActRehearsal rehearsal = builder.Acts.Rehearsal;

        rehearsal.Show(file, 0, new Entity[] { builder.Find(Ada), builder.Find(Bram) }, new Entity[] { builder.Find(Cato), builder.Find(Daan) });
        rehearsal.PlayTo(ActStateType.Enter, 0.5f);
        string first = builder.Playing(Ada);
        string second = builder.Playing(Cato);

        Vector3.Distance(builder.Place(Bram), builder.Place(Daan)).Should().BeLessThan(0.001f);
        first.Should().NotBeEmpty();
        second.Should().Be(first);
        rehearsal.End();
        builder.Playing(Cato).Should().BeEmpty();
    }

    [Fact]
    public void AToolIsToldWhatAVersionLacksWhereItShowsItAndStandsThemOnTheGroundThere()
    {
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" } ], \"versions\": [ "
            + PairVersion("Near", version: ", \"needs\": [ { \"type\": \"distance\", \"of\": \"Lead\", \"against\": \"Other\", \"to\": 1 } ]") + ", " + PairVersion("Usual") + " ] }";
        using ActTableTestsBuilder builder = new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -2), "Ada").WithPerson(Bram, new Vector3(0, 0, 2), "Bram")
            .WithBox(new Vector3(0, 0.05f, 1.2f), new Vector3(1, 0.05f, 1)).WithAct(act).Build();
        ActFile file = builder.Extension.Library.Find(ActTableTestsBuilder.Act)!;
        ActRehearsal rehearsal = builder.Acts.Rehearsal;
        ActRefusal[] why = new ActRefusal[2];

        rehearsal.Show(file, 1, new Entity[] { builder.Find(Ada), builder.Find(Bram) }, ReadOnlySpan<Entity>.Empty);
        rehearsal.Ask(why);

        why[0].Type.Should().Be(ActRefusalType.TooFar, "they came from four metres apart");
        why[1].Type.Should().Be(ActRefusalType.None);
        rehearsal.GetStand(0).Y.Should().BeApproximately(0, 0.001f);
        rehearsal.GetStand(1).Y.Should().BeApproximately(0.1f, 0.001f);
        builder.Place(Bram).Y.Should().BeApproximately(0.1f, 0.001f);
        rehearsal.End();
    }

    [Fact]
    public void APropThatSlipsFromTheirHandsEndsTheAct()
    {
        using ActTableTestsBuilder builder = Porters().Build();
        int run = builder.Start(given: Give(builder, 2));
        builder.RunTo(run, ActStateType.Hold);

        builder.Props.Holds.Release(builder.Acts.GetSpot(run), Vector3.Zero);
        builder.Run(1.5f);

        builder.WasTold(ActEventType.Cut).Should().BeTrue();
        builder.Acts.GetState(run).Should().Be(ActStateType.None);
        builder.Place(Crate).Y.Should().BeApproximately(0, 0.02f);
    }

    [Fact]
    public void APropInHandsOrTooHeavyForThoseWhoAreThereIsRefusedInWords()
    {
        using ActTableTestsBuilder builder = Porters(150).Build();
        string tooHeavy = builder.Refuse(given: Give(builder, 2));
        int run = builder.Start(given: Give(builder, 3));
        builder.Acts.Withdraw(run);
        HoldDescription hold = HoldDescription.Default();
        builder.Props.Holds.Hold(builder.Find(Daan), builder.Find(Crate), in hold);
        string inHands = builder.Refuse(given: Give(builder, 3));

        run.Should().BeGreaterThan(0, "three can lift what two can't");
        tooHeavy.Should().Be("Crate is too heavy for those who are there.");
        inHands.Should().Be("Crate is in somebody's hands, sat on or broken.");
    }

    // Two to four beside a crate that is lifted 0.6 m, held while they walk and put down again.
    private static ActTableTestsBuilder Porters(float mass = 14, string spot = "", Vector3? ada = null)
    {
        string warp = "{ \"binding\": \"Crate\", \"kind\": \"warp\", \"clips\": [ { \"type\": \"warp\", \"start\": 0.2, \"length\": 0.8, \"target\": { \"binding\": \"";
        string act = "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }, { \"name\": \"Third\", \"from\": \"given\", \"optional\": true }, { \"name\": \"Fourth\", \"from\": \"given\", \"optional\": true } ], "
            + "\"things\": [ { \"name\": \"Crate\" } ], \"spot\": { \"at\": \"Crate\", \"follows\": \"Lead\"" + spot + " }, \"versions\": [ { \"name\": \"Usual\", "
            + "\"marks\": { \"Lead\": { \"at\": [0.5, 0] }, \"Other\": { \"at\": [-0.5, 0] }, \"Third\": { \"at\": [0.5, -0.6] }, \"Fourth\": { \"at\": [-0.5, -0.6] }, \"Crate\": { \"height\": 0.6 } }, "
            + "\"meets\": { \"Down\": { \"at\": [0, 0] } }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip", 1.2f) + ", " + warp + "Crate\", \"place\": \"Mark\" } } ] } ] }"
            + Part("hold", Events("Lead", "{ \"name\": \"Round\", \"time\": 0.5 }"), Play("Third", "Take.slclip", 0.5f), Play("Fourth", "Take.slclip", 0.5f), Play("Other", "Take.slclip", 0.5f))
            + Part("leave", Play("Lead", "Give.slclip", 1.2f), warp + "Spot\", \"place\": \"Down\" } } ] }") + " } ] }";
        return new ActTableTestsBuilder().WithPerson(Ada, ada ?? new Vector3(-1.5f, 0, -1), "Ada").WithPerson(Bram, new Vector3(1.5f, 0, -1), "Bram")
            .WithPerson(Cato, new Vector3(-1.5f, 0, -2), "Cato").WithPerson(Daan, new Vector3(1.5f, 0, -2), "Daan").WithCrate(Vector3.Zero, mass).WithAct(act);
    }

    private static Dictionary<string, Entity> Give(ActTableTestsBuilder builder, int people)
    {
        Dictionary<string, Entity> given = new Dictionary<string, Entity> { ["Crate"] = builder.Find(Crate) };
        if (people > 2)
        {
            given["Third"] = builder.Find(Cato);
        }

        if (people > 3)
        {
            given["Fourth"] = builder.Find(Daan);
        }

        return given;
    }

    internal static string LeadAlong()
    {
        return "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }, { \"name\": \"Third\", \"from\": \"given\", \"optional\": true, \"leave\": \"carryOn\" } ], \"spot\": { \"at\": \"Lead\", \"follows\": \"Lead\" }, \"versions\": [ "
            + "{ \"name\": \"Usual\", \"marks\": { \"Lead\": { \"at\": [0, 0] }, \"Other\": { \"at\": [0.6, 0] }, \"Third\": { \"at\": [-0.6, 0] } }, \"enter\": { \"lanes\": [ " + Play("Lead", "Give.slclip", 0.5f) + " ] }"
            + Part("hold", Events("Lead", "{ \"name\": \"Round\", \"time\": 0.5 }"), Play("Third", "Take.slclip", 0.5f)) + " } ] }";
    }

    private static ActTableTestsBuilder Two()
    {
        return new ActTableTestsBuilder().WithPerson(Ada, new Vector3(0, 0, -3), "Ada").WithPerson(Bram, new Vector3(1, 0, 2), "Bram");
    }
}
