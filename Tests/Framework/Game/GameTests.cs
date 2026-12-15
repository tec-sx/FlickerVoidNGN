using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests;

public class GameTests
{
    [Fact]
    public void KitsAreLoadedByWhatTheyRequireThenStarted()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestKit society = new GameTestsBuilder.TestKit("Society", builder.Calls, "Objects");
        GameTestsBuilder.TestKit objects = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        builder.WithKit(society).WithKit(objects);

        using Game game = builder.Build();

        builder.Calls.Should().Equal("Objects.Load", "Society.Load", "Objects.Start", "Society.Start");
        game.Kits.All.ToArray().Should().Equal(objects, society);
        game.Kits.Get<GameTestsBuilder.TestKit>().Should().BeSameAs(objects);
    }

    [Fact]
    public void AKitThatRequiresAKitTheGameLacksStopsTheGame()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        builder.WithKit(new GameTestsBuilder.TestKit("Society", builder.Calls, "Objects"));

        Action create = () => builder.Build();

        create.Should().Throw<InvalidOperationException>().WithMessage("*Society*Objects*");
    }

    [Fact]
    public void KitsThatRequireEachOtherStopTheGame()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        builder.WithKit(new GameTestsBuilder.TestKit("Society", builder.Calls, "Objects"));
        builder.WithKit(new GameTestsBuilder.TestKit("Objects", builder.Calls, "Society"));

        Action create = () => builder.Build();

        create.Should().Throw<InvalidOperationException>().WithMessage("*require each other*");
    }

    [Fact]
    public void TheStartSceneLoadsAndPlays()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene();
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        kit.OnLoad = game => game.Components.Register(new GameTestsBuilder.MarkerKind(builder.Calls));
        builder.WithKit(kit);

        using Game game = builder.Build();

        game.Scenes.Main.Should().NotBeNull();
        game.IsPlaying.Should().BeTrue();
        builder.Calls.Should().Contain("marker.Activate 1");
        game.Names.Find(new EntityId(2)).IsNone.Should().BeFalse();
    }

    [Fact]
    public void SystemsRunInTheirPlacesInTheFrameEachInItsOrder()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene();
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        int movedInSimulated = -1;
        int movedInAnimated = -1;
        bool move = false;
        kit.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem late = new GameTestsBuilder.TestSystem("late", builder.Calls);
            GameTestsBuilder.TestSystem logic = new GameTestsBuilder.TestSystem("logic", builder.Calls);
            logic.OnUpdate = time =>
            {
                if (!move)
                {
                    return;
                }

                Entity door = game.Names.Find(new EntityId(1));
                Transform place = game.Transforms.GetLocal(door);
                place.Position.X += 1;
                game.Transforms.SetLocal(door, place);
            };
            GameTestsBuilder.TestSystem simulated = new GameTestsBuilder.TestSystem("simulated", builder.Calls);
            simulated.OnUpdate = time => movedInSimulated = game.Transforms.Moved.Length;
            GameTestsBuilder.TestSystem animated = new GameTestsBuilder.TestSystem("animated", builder.Calls);
            animated.OnUpdate = time => movedInAnimated = game.Transforms.Moved.Length;
            game.Frame.Add(FramePhaseType.Interface, new GameTestsBuilder.TestSystem("interface", builder.Calls));
            game.Frame.Add(FramePhaseType.Presentation, new GameTestsBuilder.TestSystem("presentation", builder.Calls));
            game.Frame.Add(FramePhaseType.Animated, animated);
            game.Frame.Add(FramePhaseType.Simulated, simulated);
            game.Frame.Add(FramePhaseType.Logic, late, 10);
            game.Frame.Add(FramePhaseType.Logic, logic);
        };
        builder.WithKit(kit);
        using Game game = builder.Build();
        GameTestsBuilder.Step(game, 0.1f);
        GameTestsBuilder.Step(game, 0.1f);
        builder.Calls.Clear();
        move = true;

        GameTestsBuilder.Step(game, 0.1f);

        builder.Calls.Should().Equal("logic.Update", "late.Update", "simulated.Update", "animated.Update", "presentation.Update", "interface.Update");
        movedInSimulated.Should().Be(0);
        movedInAnimated.Should().Be(2);
    }

    [Fact]
    public void WhileNotPlayingOnlyTheSystemsThatRunWhileEditingRunAndTimeStands()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene().NotPlaying();
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        kit.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem looks = new GameTestsBuilder.TestSystem("looks", builder.Calls);
            looks.RunsWhileEditing = true;
            game.Frame.Add(FramePhaseType.Presentation, looks);
            game.Frame.Add(FramePhaseType.Simulated, new GameTestsBuilder.TestSystem("doors", builder.Calls));
            game.Components.Register(new GameTestsBuilder.MarkerKind(builder.Calls));
        };
        builder.WithKit(kit);
        using Game game = builder.Build();
        game.Clock.Speed = 3600;
        builder.Calls.Clear();

        GameTestsBuilder.Step(game, 1);
        float hour = game.Clock.Hour;
        game.Play();
        GameTestsBuilder.Step(game, 1);

        hour.Should().Be(0);
        game.Clock.Hour.Should().BeApproximately(1, 0.001f);
        builder.Calls.Should().Equal("looks.Update", "marker.Activate 1", "doors.Update", "looks.Update");
    }

    [Fact]
    public void WhilePausedOnlyTheSystemsThatRunWhilePausedRunWithNoGameTime()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Interface", builder.Calls);
        float menuSeconds = -1;
        float menuUnscaled = -1;
        kit.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem menu = new GameTestsBuilder.TestSystem("menu", builder.Calls);
            menu.RunsWhilePaused = true;
            menu.OnUpdate = time =>
            {
                menuSeconds = time.Seconds;
                menuUnscaled = time.UnscaledSeconds;
            };
            game.Frame.Add(FramePhaseType.Interface, menu);
            game.Frame.Add(FramePhaseType.Logic, new GameTestsBuilder.TestSystem("quests", builder.Calls));
        };
        builder.WithKit(kit);
        using Game game = builder.Build();
        Tag pause = game.Tags.Declare("Pause.Menu");
        game.Clock.Speed = 3600;
        builder.Calls.Clear();

        game.Pauses.Set(pause, true);
        GameTestsBuilder.Step(game, 0.5f);

        game.Pauses.IsPaused.Should().BeTrue();
        game.Pauses.Has(pause).Should().BeTrue();
        builder.Calls.Should().Equal("menu.Update");
        menuSeconds.Should().Be(0);
        menuUnscaled.Should().BeApproximately(0.5f, 0.0001f);
        game.Clock.Hour.Should().Be(0);
    }

    [Fact]
    public void TheFrameEndTakesDestroyedEntitiesOutOfEveryTable()
    {
        string tree = """{ "states": [ { "name": "Door.Closed" } ] }""";
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene().WithFile("Trees/Door.fvstates", tree);
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        GameTestsBuilder.MarkerKind markers = new GameTestsBuilder.MarkerKind(builder.Calls);
        kit.OnLoad = game => game.Components.Register(markers);
        builder.WithKit(kit);
        using Game game = builder.Build();
        Entity door = game.Names.Find(new EntityId(1));
        Entity lamp = game.Names.Find(new EntityId(2));
        game.Behaviour.Add(door, game.Behaviour.LoadTree("Trees/Door.fvstates"));
        GameTestsBuilder.Step(game, 0.1f);

        game.Entities.Destroy(door);
        GameTestsBuilder.Step(game, 0.1f);

        game.Entities.IsAlive(door).Should().BeFalse();
        game.Names.Find(new EntityId(1)).IsNone.Should().BeTrue();
        game.Transforms.Has(door).Should().BeFalse();
        markers.Has(door).Should().BeFalse();
        game.Behaviour.Has(door).Should().BeFalse();
        game.Transforms.GetParent(lamp).IsNone.Should().BeTrue();
    }

    [Fact]
    public void ASaveAskedForInAFrameIsWrittenAtItsEndAndLaysTheGameBack()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene();
        using Game game = builder.Build();
        Tag found = game.Tags.Declare("Found.CellarKey");
        game.Facts.Declare(found, FactValue.From(false));
        game.Facts.Set(found, FactValue.From(true));
        game.Clock.Set(2, 18);

        game.Saves.Write("Quick", SaveKindType.Quick);
        GameTestsBuilder.Step(game, 0.1f);
        game.Facts.Set(found, FactValue.From(false));
        game.Clock.Set(3, 6);
        string problem;
        bool asked = game.Saves.Load("Quick", out problem);
        GameTestsBuilder.Step(game, 0.1f);

        asked.Should().BeTrue();
        builder.CountSaves(game).Should().Be(1);
        Span<SaveInfo> saves = new SaveInfo[1];
        game.Saves.List(saves);
        saves[0].Scene.Should().Be("Scenes/Start.fvscene");
        game.Facts.Get(found).AsBool.Should().BeTrue();
        game.Clock.Day.Should().Be(2);
        game.Scenes.Main!.Path.Should().Be("Scenes/Start.fvscene");
    }

    [Fact]
    public void RunFrameIsFalseOnceExitWasAskedOrTheFramesRanOut()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithFrameLimit(2);
        using Game game = builder.Build();
        using Game other = new GameTestsBuilder().Build();

        bool first = GameTestsBuilder.Step(game, 0.1f);
        bool second = GameTestsBuilder.Step(game, 0.1f);
        bool third = GameTestsBuilder.Step(game, 0.1f);
        other.RequestExit();

        first.Should().BeTrue();
        second.Should().BeTrue();
        third.Should().BeFalse();
        GameTestsBuilder.Step(other, 0.1f).Should().BeFalse();
    }

    [Fact]
    public void DisposeUnloadsTheKitsInReverseOrder()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        builder.WithKit(new GameTestsBuilder.TestKit("Society", builder.Calls, "Objects"));
        builder.WithKit(new GameTestsBuilder.TestKit("Objects", builder.Calls));
        Game game = builder.Build();
        builder.Calls.Clear();

        game.Dispose();

        builder.Calls.Should().Equal("Society.Unload", "Objects.Unload");
    }

    [Fact]
    public void TheProfileHasARowForEachStepAndSystem()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestKit kit = new GameTestsBuilder.TestKit("Objects", builder.Calls);
        kit.OnLoad = game => game.Frame.Add(FramePhaseType.Simulated, new GameTestsBuilder.TestSystem("doors", builder.Calls));
        builder.WithKit(kit);
        using Game game = builder.Build();

        GameTestsBuilder.Step(game, 0.1f);

        FrameProfile profile = game.Frame.Profile;
        List<string> names = new List<string>();
        for (int i = 0; i < profile.Count; i++)
        {
            names.Add(profile.GetName(i));
            profile.GetMilliseconds(i).Should().BeGreaterThanOrEqualTo(0);
        }

        names.Should().ContainInOrder("Flow", "Behaviour", "Physics", "Navigation", "doors", "Transforms", "Frame end");
    }

    [Fact]
    public void ArgumentsChooseTheSceneTheFramesAndTheSavesFolder()
    {
        GameOptions defaults = new GameOptions();
        defaults.StartScene = "Scenes/Title.fvscene";

        GameOptions options = GameOptions.FromArguments(new string[] { "--scene", "Scenes/Main.fvscene", "--frames", "120", "--saves", "/tmp/saves" }, defaults);
        GameOptions none = GameOptions.FromArguments(Array.Empty<string>(), defaults);

        options.StartScene.Should().Be("Scenes/Main.fvscene");
        options.FrameLimit.Should().Be(120);
        options.SavesFolder.Should().Be("/tmp/saves");
        none.StartScene.Should().Be("Scenes/Title.fvscene");
        none.FrameLimit.Should().Be(0);
    }
}
