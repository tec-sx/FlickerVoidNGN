using System.Numerics;
using System.Text;
using AwesomeAssertions;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Navigation.Movers;
using Straylight.Framework.Gameplay.Navigation.Perception;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Tests.Sweeps;
using Xunit;

namespace Straylight.Framework.Gameplay.Navigation.Tests;

/// <summary>Movers, perceivers and perceivables read from scenes and written back, the state tree tasks, and saves.</summary>
public sealed class NavigationScenesTests
{
    [Fact]
    public void TheYardsEntriesMakeAMoverAPerceiverAndAPerceivable()
    {
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity keeper = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        Entity visitor = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Visitor);

        MoverDescription mover = game.Navigation.Movers.GetDescription(keeper);
        PerceiverDescription senses = game.Navigation.Perception.GetPerceiver(keeper);
        MoverDescription plain = game.Navigation.Movers.GetDescription(visitor);

        mover.Speed.Should().Be(2);
        mover.RunSpeed.Should().Be(4);
        mover.TurnSpeed.Should().BeApproximately(MathF.PI, 0.0001f);
        mover.GroundOffset.Should().Be(0.9f);
        senses.SightRange.Should().Be(12);
        senses.SightAngle.Should().BeApproximately(MathF.Tau, 0.0001f);
        senses.HearingRange.Should().Be(8);
        senses.NeedsLineOfSight.Should().BeTrue();
        plain.Speed.Should().Be(1.4f);
        plain.RunSpeed.Should().Be(2.8f);
        game.Navigation.Perception.GetKind(visitor).Should().Be(game.Tags.Get("Perceivable.Person"));
        game.Navigation.Perception.GetHeight(visitor).Should().Be(1.5f);
        game.Navigation.Proximity.IsTracked(visitor).Should().BeTrue();
    }

    [Fact]
    public void AWrittenSceneReadsBackTheSame()
    {
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder();
        using Game game = builder.Build();

        game.Scenes.Save(game.Scenes.Main!, "Scenes/Written.slscene");
        using Stream stream = builder.Files.OpenRead("Scenes/Written.slscene");
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        string written = reader.ReadToEnd();

        written.Should().Contain("\"mover\":{\"speed\":2,\"runSpeed\":4,\"turnSpeed\":180,\"groundOffset\":0.9,\"rootMotion\":false}");
        written.Should().Contain("\"perceiver\":{\"sightRange\":12,\"sightAngle\":360,\"hearingRange\":8,\"eyeHeight\":0.7,\"lineOfSight\":true,\"interval\":0.1}");
        written.Should().Contain("\"perceivable\":{\"height\":1.5,\"kind\":\"Perceivable.Person\"}");
    }

    [Fact]
    public void EntriesThatCannotBeReadAreToldAndLeftOut()
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000001", "name": "Bad", "transform": { "position": [0, 0, 0] }, "mover": 3, "perceivable": { "kind": "Nobody.Knows" } },
                { "id": "0000000000000002", "name": "Heavy", "transform": { "position": [0, 0, 0] }, "rigidBody": { "kind": "dynamic", "shape": { "sphere": 0.3 } }, "mover": { } }
              ]
            }
            """;
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder().WithScene("Scenes/Bad.slscene", scene);
        using Game game = builder.Build("Scenes/Bad.slscene");

        string told = builder.Told();
        told.Should().Contain("its mover is not an object.");
        told.Should().Contain("its perceivable's kind is not a declared tag.");
        told.Should().Contain("A mover's body is kinematic.");
        game.Navigation.Movers.Count.Should().Be(0);
        game.Navigation.Perception.PerceivableCount.Should().Be(0);
    }

    [Fact]
    public void AStateTreeWalksTheKeeperRoundTheWallTurnsItAndStopsIt()
    {
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity keeper = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        NavigationScenesTestsBuilder.StartKeeper(game);

        float seconds = NavigationScenesTestsBuilder.RunUntilIn(game, keeper, "Keeper.Rest", 20);

        seconds.Should().BeGreaterThan(10.0f / 2);
        Vector3 place = game.Transforms.GetWorldPosition(keeper);
        place.X.Should().BeApproximately(5, 0.01f);
        place.Z.Should().BeApproximately(0, 0.01f);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, game.Transforms.GetWorldRotation(keeper));
        forward.Z.Should().BeApproximately(1, 0.01f);
        game.Navigation.Movers.GetState(keeper).Should().Be(MoverStateType.Idle);
    }

    [Fact]
    public void AWalkWithNoWayFailsTheTask()
    {
        string tree = NavigationScenesTestsBuilder.KeeperTree.Replace("[5, 0, 0]", "[50, 0, 0]");
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder().WithTree(tree);
        using Game game = builder.Build();
        Entity keeper = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        NavigationScenesTestsBuilder.StartKeeper(game);

        float seconds = NavigationScenesTestsBuilder.RunUntilIn(game, keeper, "Keeper.Lost", 2);

        seconds.Should().BeGreaterThan(0);
        game.Navigation.Movers.GetState(keeper).Should().Be(MoverStateType.Blocked);
    }

    [Fact]
    public void LeavingTheWalkStopsTheKeeper()
    {
        string tree = NavigationScenesTestsBuilder.KeeperTree.Replace("""{ "on": "succeeded", "to": "Keeper.Aim" }""", """{ "on": "succeeded", "to": "Keeper.Aim" }, { "signal": "Signal.Halt", "to": "Keeper.Lost" }""");
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder().WithTree(tree);
        using Game game = builder.Build();
        Entity keeper = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        NavigationScenesTestsBuilder.StartKeeper(game);
        NavigationScenesTestsBuilder.Run(game, 1);

        game.Behaviour.Signal(keeper, game.Tags.Get("Signal.Halt"));
        NavigationScenesTestsBuilder.Run(game, 0.1f);
        Vector3 stopped = game.Transforms.GetWorldPosition(keeper);
        NavigationScenesTestsBuilder.Run(game, 1);

        game.Behaviour.IsIn(keeper, game.Tags.Get("Keeper.Lost")).Should().BeTrue();
        game.Navigation.Movers.GetState(keeper).Should().Be(MoverStateType.Idle);
        game.Transforms.GetWorldPosition(keeper).Should().Be(stopped);
    }

    [Fact]
    public void ASaveLaidBackGoesOnWalkingAndKeepsWhatWasSeen()
    {
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity keeper = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        Entity visitor = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Visitor);
        game.Navigation.Movers.MoveTo(keeper, new Vector3(5, 0, 0), false);
        NavigationScenesTestsBuilder.Run(game, 1);
        bool sawBefore = game.Navigation.Perception.CanSee(keeper, visitor);
        Vector3 saved = game.Transforms.GetWorldPosition(keeper);
        game.Saves.Write("Quick", SaveKindType.Quick);
        NavigationScenesTestsBuilder.Run(game, 1);

        game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        NavigationScenesTestsBuilder.Run(game, 1f / 60);
        Entity loaded = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Keeper);
        Entity loadedVisitor = NavigationScenesTestsBuilder.Find(game, NavigationScenesTestsBuilder.Visitor);
        Vector3 laidBack = game.Transforms.GetWorldPosition(loaded);
        bool sawAfter = game.Navigation.Perception.CanSee(loaded, loadedVisitor);
        int seenAfter = 0;
        for (int i = 0; i < 12; i++)
        {
            NavigationScenesTestsBuilder.Run(game, 1f / 60);
            seenAfter += game.Navigation.Perception.Seen.Length;
        }

        float arrived = -1;
        for (int i = 1; i <= 600 && arrived < 0; i++)
        {
            NavigationScenesTestsBuilder.Run(game, 1f / 60);
            if (game.Navigation.Movers.GetState(loaded) == MoverStateType.Idle)
            {
                arrived = i / 60f;
            }
        }

        sawBefore.Should().BeTrue();
        Vector2.Distance(new Vector2(laidBack.X, laidBack.Z), new Vector2(saved.X, saved.Z)).Should().BeLessThan(0.1f);
        sawAfter.Should().BeTrue();
        seenAfter.Should().Be(0);
        arrived.Should().BeGreaterThan(0);
        game.Transforms.GetWorldPosition(loaded).X.Should().BeApproximately(5, 0.01f);
    }

    [Fact]
    public void ASweepOfWrongValuesInTheNavigationRowsThrowsNothingAndTellsEveryValueOfTheWrongKind()
    {
        const string sample = """
            { "mover": { "speed": 2, "runSpeed": 4, "turnSpeed": 180, "groundOffset": 0.9 },
              "perceiver": { "sightRange": 12, "sightAngle": 360, "hearingRange": 8, "eyeHeight": 0.7, "interval": 0.1 },
              "perceivable": { "height": 1.5 } }
            """;

        SweepResult result = Sweep.Run(sample, ReadKeeper, TimeSpan.FromSeconds(10));

        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadKeeper(SweepCase item)
    {
        string parts = item.Json.Substring(1, item.Json.Length - 2);
        if (parts.Length > 0)
        {
            parts = ", " + parts;
        }

        string scene = "{ \"entities\": [ { \"id\": \"0000000000000003\", \"name\": \"Keeper\", \"transform\": { \"position\": [0, 0.9, 0] }, "
            + "\"rigidBody\": { \"kind\": \"kinematic\", \"layer\": \"character\", \"shape\": { \"capsule\": [0.3, 1.8] } }" + parts + " } ] }";
        NavigationScenesTestsBuilder builder = new NavigationScenesTestsBuilder().WithScene("Scenes/Sweep.slscene", scene);
        using Game game = builder.Build("Scenes/Sweep.slscene");
        NavigationScenesTestsBuilder.Run(game, 0.1f);
        return builder.Told().Contains("Warning", StringComparison.Ordinal) || builder.Told().Contains("Keeper (", StringComparison.Ordinal);
    }
}
