using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Tests;

public class GameTests
{
    [Fact]
    public void ModulesAreLoadedInTheOrderListedThenStarted()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestModule music = new GameTestsBuilder.TestModule("Music", builder.Calls);
        GameTestsBuilder.TestModule doors = new GameTestsBuilder.TestModule("Doors", builder.Calls);
        builder.WithModule(music).WithModule(doors);

        using Game game = builder.Build();

        builder.Calls.Should().Equal("Music.Load", "Doors.Load", "Music.Start", "Doors.Start");
        game.Modules.All.ToArray().Should().Equal(music, doors);
        game.Modules.Get<GameTestsBuilder.TestModule>().Should().BeSameAs(music);
    }

    [Fact]
    public void TheDataFolderIsReadOnceTheModulesDeclaredTheirKinds()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithFile("Data/Ale.sldata", "{ \"type\": \"drink\", \"id\": \"Drink.Ale\" }");
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Drinks", builder.Calls);
        module.OnLoad = game =>
        {
            game.Tags.Declare("Drink.Ale");
            GameTestsJson json = new GameTestsJson(game.Rules.CreateJsonOptions());
            game.Definitions.RegisterKind("drink", json.Drink);
        };
        builder.WithModule(module);
        GameOptions options = builder.CreateOptions();
        options.DataFolder = "Data";

        using Game game = Game.Create(options);

        game.Definitions.Get<Drink>(game.Tags.Get("Drink.Ale")).Should().NotBeNull();
    }

    /// <summary>A kind of data a module declares.</summary>
    public sealed class Drink : Definition
    {
    }

    [Fact]
    public void TheStartSceneLoadsAndPlays()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene();
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        module.OnLoad = game => game.Components.Register(new GameTestsBuilder.MarkerKind(builder.Calls));
        builder.WithModule(module);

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
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        int movedInSimulated = -1;
        int movedInAnimated = -1;
        bool move = false;
        module.OnLoad = game =>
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
            game.Frame.Add(FramePhaseType.Settled, new GameTestsBuilder.TestSystem("settled", builder.Calls));
            game.Frame.Add(FramePhaseType.Interface, new GameTestsBuilder.TestSystem("interface", builder.Calls));
            game.Frame.Add(FramePhaseType.Presentation, new GameTestsBuilder.TestSystem("presentation", builder.Calls));
            game.Frame.Add(FramePhaseType.Animated, animated);
            game.Frame.Add(FramePhaseType.Simulated, simulated);
            game.Frame.Add(FramePhaseType.Logic, late, 10);
            game.Frame.Add(FramePhaseType.Logic, logic);
        };
        builder.WithModule(module);
        using Game game = builder.Build();
        GameTestsBuilder.Step(game, 0.1f);
        GameTestsBuilder.Step(game, 0.1f);
        builder.Calls.Clear();
        move = true;

        GameTestsBuilder.Step(game, 0.1f);

        builder.Calls.Should().Equal("logic.Update", "late.Update", "simulated.Update", "animated.Update", "presentation.Update", "interface.Update", "settled.Update");
        movedInSimulated.Should().Be(0);
        movedInAnimated.Should().Be(2);
    }

    [Fact]
    public void TheScenesPlayerIsTheGamesUntilTheyAreGone()
    {
        using Game game = new GameTestsBuilder()
            .WithFile("Scenes/Hall.slscene", "{ \"entities\": [ { \"id\": \"00000000000000a1\", \"name\": \"Ada\", \"player\": { } } ] }")
            .Build();
        long before = game.RuleChanges.Number;

        game.Scenes.Load("Scenes/Hall.slscene");
        Entity ada = game.Player;
        long after = game.RuleChanges.Number;
        Entity named = game.Names.Find(new EntityId(0xa1));
        game.Entities.Destroy(ada);
        GameTestsBuilder.Step(game, 0.02f);

        ada.IsNone.Should().BeFalse();
        ada.Should().Be(named);
        after.Should().BeGreaterThan(before, "rules that ask about the player are asked again");
        game.Player.IsNone.Should().BeTrue();
    }

    [Fact]
    public void WhileNotPlayingOnlyTheSystemsThatRunWhileEditingRunAndTimeStands()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene().NotPlaying();
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        module.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem looks = new GameTestsBuilder.TestSystem("looks", builder.Calls);
            looks.RunsWhileEditing = true;
            game.Frame.Add(FramePhaseType.Presentation, looks);
            game.Frame.Add(FramePhaseType.Simulated, new GameTestsBuilder.TestSystem("doors", builder.Calls));
            game.Components.Register(new GameTestsBuilder.MarkerKind(builder.Calls));
        };
        builder.WithModule(module);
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
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Interface", builder.Calls);
        float menuSeconds = -1;
        float menuUnscaled = -1;
        module.OnLoad = game =>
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
        builder.WithModule(module);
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
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene().WithFile("Trees/Door.slstates", tree);
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        GameTestsBuilder.MarkerKind markers = new GameTestsBuilder.MarkerKind(builder.Calls);
        module.OnLoad = game => game.Components.Register(markers);
        builder.WithModule(module);
        using Game game = builder.Build();
        Entity door = game.Names.Find(new EntityId(1));
        Entity lamp = game.Names.Find(new EntityId(2));
        game.Behaviour.Add(door, game.Behaviour.LoadTree("Trees/Door.slstates"));
        GameTestsBuilder.Step(game, 0.1f);

        long number = game.RuleChanges.Number;
        game.Entities.Destroy(door);
        GameTestsBuilder.Step(game, 0.1f);

        game.RuleChanges.Number.Should().BeGreaterThan(number, "a condition about the door reads otherwise now");
        game.Entities.IsAlive(door).Should().BeFalse();
        game.Names.Find(new EntityId(1)).IsNone.Should().BeTrue();
        game.Transforms.Has(door).Should().BeFalse();
        markers.Has(door).Should().BeFalse();
        game.Behaviour.Has(door).Should().BeFalse();
        game.Transforms.GetParent(lamp).IsNone.Should().BeTrue();
    }

    [Fact]
    public void ASettledSystemRunsAfterTheFrameEndAndSeesWhatATravelLoaded()
    {
        string yard = """{ "entities": [ { "id": "0000000000000003", "name": "Gate" } ] }""";
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene().WithFile("Scenes/Yard.slscene", yard);
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Camera", builder.Calls);
        string presented = "";
        string settled = "";
        module.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem before = new GameTestsBuilder.TestSystem("presentation", builder.Calls);
            before.OnUpdate = time => presented = game.Scenes.Main!.Path;
            GameTestsBuilder.TestSystem after = new GameTestsBuilder.TestSystem("settled", builder.Calls);
            after.OnUpdate = time => settled = game.Scenes.Main!.Path;
            game.Frame.Add(FramePhaseType.Presentation, before);
            game.Frame.Add(FramePhaseType.Settled, after);
        };
        builder.WithModule(module);
        using Game game = builder.Build();

        game.Scenes.Travel("Scenes/Yard.slscene", Tag.None);
        GameTestsBuilder.Step(game, 0.1f);

        presented.Should().Be("Scenes/Start.slscene");
        settled.Should().Be("Scenes/Yard.slscene");
        List<string> names = new List<string>();
        for (int i = 0; i < game.Frame.Profile.Count; i++)
        {
            names.Add(game.Frame.Profile.GetName(i));
        }

        names.Should().ContainInOrder("presentation", "Frame end", "settled");
    }

    [Fact]
    public void WhatASettledSystemDestroysLeavesEveryTableInTheSameFrame()
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithStartScene();
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        GameTestsBuilder.MarkerKind markers = new GameTestsBuilder.MarkerKind(builder.Calls);
        Entity door = Entity.None;
        module.OnLoad = game =>
        {
            game.Components.Register(markers);
            GameTestsBuilder.TestSystem breaker = new GameTestsBuilder.TestSystem("breaker", builder.Calls);
            breaker.OnUpdate = time =>
            {
                if (!door.IsNone)
                {
                    game.Entities.Destroy(door);
                }
            };
            game.Frame.Add(FramePhaseType.Settled, breaker);
        };
        builder.WithModule(module);
        using Game game = builder.Build();
        door = game.Names.Find(new EntityId(1));

        GameTestsBuilder.Step(game, 0.1f);

        game.Entities.IsAlive(door).Should().BeFalse();
        markers.Has(door).Should().BeFalse();
        game.Transforms.Has(door).Should().BeFalse();
        game.Names.Find(new EntityId(1)).IsNone.Should().BeTrue();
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
        SaveInfo[] saves = game.Saves.List();
        saves[0].Scene.Should().Be("Scenes/Start.slscene");
        game.Facts.Get(found).AsBool.Should().BeTrue();
        game.Clock.Day.Should().Be(2);
        game.Scenes.Main!.Path.Should().Be("Scenes/Start.slscene");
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
    public void DisposeUnloadsTheModulesInReverseOrder()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        builder.WithModule(new GameTestsBuilder.TestModule("Music", builder.Calls));
        builder.WithModule(new GameTestsBuilder.TestModule("Doors", builder.Calls));
        Game game = builder.Build();
        builder.Calls.Clear();

        game.Dispose();

        builder.Calls.Should().Equal("Doors.Unload", "Music.Unload");
    }

    [Fact]
    public void TheProfileHasARowForEachStepAndSystem()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        module.OnLoad = game => game.Frame.Add(FramePhaseType.Simulated, new GameTestsBuilder.TestSystem("doors", builder.Calls));
        builder.WithModule(module);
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
    public void TheProfileKeepsTheFrameBeforeWholeWhileThisOneIsMeasured()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        List<int> seen = new List<int>();
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Objects", builder.Calls);
        module.OnLoad = game =>
        {
            GameTestsBuilder.TestSystem doors = new GameTestsBuilder.TestSystem("doors", builder.Calls);
            doors.OnUpdate = time => seen.Add(game.Frame.Profile.PreviousCount);
            game.Frame.Add(FramePhaseType.Simulated, doors);
        };
        builder.WithModule(module);
        using Game game = builder.Build();

        GameTestsBuilder.Step(game, 0.1f);
        GameTestsBuilder.Step(game, 0.1f);

        FrameProfile profile = game.Frame.Profile;
        seen[1].Should().Be(profile.Count, "a system measuring this frame reads the last one whole");
        profile.PreviousCount.Should().Be(profile.Count);
        profile.GetPreviousName(0).Should().Be(profile.GetName(0));
        profile.GetPreviousMilliseconds(0).Should().BeGreaterThanOrEqualTo(0);
    }

    [Fact]
    public void ArgumentsChooseTheSceneTheMoodTheFramesAndTheSavesFolder()
    {
        GameOptions defaults = new GameOptions();
        defaults.StartScene = "Scenes/Title.slscene";

        GameOptions options = GameOptions.FromArguments(new string[] { "--scene", "Scenes/Main.slscene", "--mood", "Moods/Dusk.slmood", "--frames", "120", "--saves", "/tmp/saves" }, defaults);
        GameOptions none = GameOptions.FromArguments(Array.Empty<string>(), defaults);

        options.StartScene.Should().Be("Scenes/Main.slscene");
        options.Mood.Should().Be("Moods/Dusk.slmood");
        options.FrameLimit.Should().Be(120);
        options.SavesFolder.Should().Be("/tmp/saves");
        none.StartScene.Should().Be("Scenes/Title.slscene");
        none.Mood.Should().BeNull();
        none.FrameLimit.Should().Be(0);
    }

    [Fact]
    public void ArgumentsKeepWhatTheDefaultsName()
    {
        GameOptions defaults = new GameOptions();
        defaults.TagsFile = "Tags.sltags";
        defaults.DataFolder = "Data";

        GameOptions options = GameOptions.FromArguments(Array.Empty<string>(), defaults);

        options.TagsFile.Should().Be("Tags.sltags");
        options.DataFolder.Should().Be("Data");
    }

    [Fact]
    public void ASystemThatThrowsIsStoppedAndToldWhileTheFrameGoesOnUntilASceneIsLoaded()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        GameTestsBuilder.TestSystem broken = new GameTestsBuilder.TestSystem("broken", builder.Calls);
        GameTestsBuilder.TestSystem after = new GameTestsBuilder.TestSystem("after", builder.Calls);
        GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Wells", builder.Calls);
        module.OnLoad = game =>
        {
            game.Components.Register(new GameTestsBuilder.MarkerKind(builder.Calls));
            game.Frame.Add(FramePhaseType.Logic, broken);
            game.Frame.Add(FramePhaseType.Logic, after);
        };
        using Game game = builder.WithModule(module).WithStartScene().Build();
        GameTestsBuilder.Step(game, 0.1f);
        GameTestsBuilder.Step(game, 0.1f);
        broken.OnUpdate = time => throw new InvalidOperationException("The well is dry.");
        GameTestsBuilder.Step(game, 0.1f);
        builder.Calls.Clear();

        bool ran = GameTestsBuilder.Step(game, 0.1f) && GameTestsBuilder.Step(game, 0.1f);
        string[] stopped = builder.Calls.ToArray();
        bool wasStopped = broken.IsStopped;
        broken.OnUpdate = null;
        game.Scenes.Travel("Scenes/Start.slscene", Tag.None);
        GameTestsBuilder.Step(game, 0.1f);
        builder.Calls.Clear();
        GameTestsBuilder.Step(game, 0.1f);
        game.Engine.Log.Flush();

        ran.Should().BeTrue();
        wasStopped.Should().BeTrue();
        stopped.Should().NotContain("broken.Update");
        stopped.Should().Contain("after.Update");
        builder.Calls.Should().Contain("broken.Update");
        broken.IsStopped.Should().BeFalse();
        int told = 0;
        for (int i = 0; i < builder.Output.Count; i++)
        {
            string line = builder.Output.GetText(i).ToString();
            if (line.Contains("'broken'") && line.Contains("Scenes/Start.slscene"))
            {
                told++;
            }
        }

        told.Should().Be(1);
    }

    [Fact]
    public void AModuleThatFailsToUnloadDoesNotHideWhyTheStartFailed()
    {
        GameTestsBuilder builder = new GameTestsBuilder()
            .WithModule(new FailingModule("Leaving.", null))
            .WithModule(new FailingModule(null, "The well is dry."));

        Action start = () => builder.Build();

        start.Should().Throw<InvalidOperationException>().WithMessage("The well is dry.");
    }

    private sealed class FailingModule : GameModule
    {
        private readonly string? _unload;
        private readonly string? _start;

        public FailingModule(string? unload, string? start)
        {
            _unload = unload;
            _start = start;
        }

        public override string Name
        {
            get
            {
                return "failing";
            }
        }

        public override void Load(Game game)
        {
        }

        public override void Start(Game game)
        {
            if (_start is not null)
            {
                throw new InvalidOperationException(_start);
            }
        }

        public override void Unload(Game game)
        {
            if (_unload is not null)
            {
                throw new InvalidOperationException(_unload);
            }
        }
    }

    [Fact]
    public void ACheckReadsAllTheContentAndCountsWhatIsWrong()
    {
        GameTestsBuilder builder = new GameTestsBuilder();
        builder.WithFile("Scenes/Good.slscene", """{ "entities": [ { "id": "00000000000000b1", "name": "Well", "transform": {} } ] }""")
            .WithFile("Templates/Good.slentity", """{ "entities": [ { "id": "0000000000000001", "name": "Barrel", "transform": {} } ] }""");
        using (Game good = builder.Build())
        {
            long none = ContentCheck.Run(good);
            none.Should().Be(0, Told(builder));
        }

        builder.WithFile("Scenes/Tags.slscene", """{ "entities": [ { "id": "00000000000000b2", "name": "Well", "tags": [ "Nobody.Declared" ] } ] }""")
            .WithFile("Scenes/Broken.slscene", "{ \"entities\": 3 }")
            .WithFile("Templates/Broken.slentity", "{")
            .WithFile("Flows/Broken.slflow", "{")
            .WithFile("Trees/Broken.slstates", "{");
        using Game wrong = builder.Build();

        long problems = ContentCheck.Run(wrong);

        problems.Should().Be(5);
        string told = Told(builder);
        told.Should().Contain("Tags.slscene").And.Contain("Scenes/Broken.slscene").And.Contain("Broken.slentity").And.Contain("Broken.slflow").And.Contain("Broken.slstates");
    }

    [Theory]
    [InlineData("Sounds/Lost.slsound")]
    [InlineData("Sounds/Lost.slmix")]
    [InlineData("Moods/Lost.slmood")]
    [InlineData("Moods/Lost.sllens")]
    [InlineData("Moods/Lost.slflare")]
    [InlineData("Sequences/Lost.slsequence")]
    [InlineData("Actors/Lost.slactor")]
    [InlineData("Actors/Lost.slanim")]
    [InlineData("Actors/Lost.slmotions")]
    [InlineData("Actors/Lost.slblend")]
    [InlineData("Actors/Lost.slskeleton")]
    [InlineData("Actors/Lost.slclip")]
    [InlineData("Solids/Lost.slsolid")]
    public void ACheckReadsAFileNoSceneNames(string path)
    {
        GameTestsBuilder builder = new GameTestsBuilder().WithSound();
        builder.WithFile(path, "{");
        using Game game = builder.Build();

        long problems = ContentCheck.Run(game);

        problems.Should().Be(1, Told(builder));
        Told(builder).Should().Contain(path);
    }

    [Fact]
    public void ACheckAsksTheModulesAboutTheFilesNoPartReads()
    {
        CheckingModule module = new CheckingModule();
        GameTestsBuilder builder = new GameTestsBuilder().WithModule(module);
        builder.WithFile("Weather/Rain.slrain", "{}").WithFile("Weather/Notes.txt", "").WithFile("Sounds/Bell.slsound", "{}").WithFile("Flows/Good.slflow", "{}");
        using Game game = builder.Build();

        ContentCheck.Run(game);

        module.Asked.Should().Contain("Weather/Rain.slrain").And.Contain("Weather/Notes.txt").And.NotContain("Flows/Good.slflow");
    }

    [Fact]
    public void ACheckLeavesOutWhatCameWithAModuleTheGameHasNotSwitchedOn()
    {
        CheckingModule module = new CheckingModule();
        GameTestsBuilder builder = new GameTestsBuilder().WithModule(module);
        builder.WithFile("Extensions/Checking/Rain.slrain", "{}").WithFile("Extensions/Other/Broken.slentity", "{").WithFile("Kits/Other/Broken.slflow", "{");
        using Game game = builder.Build();

        long problems = ContentCheck.Run(game);

        problems.Should().Be(0, Told(builder));
        module.Asked.Should().Equal("Extensions/Checking/Rain.slrain");
    }

    private sealed class CheckingModule : GameModule
    {
        public readonly List<string> Asked = new List<string>();

        public override string Name
        {
            get
            {
                return "Checking";
            }
        }

        public override void Load(Game game)
        {
        }

        public override bool Check(Game game, string path)
        {
            Asked.Add(path);
            return path.EndsWith(".slrain", StringComparison.Ordinal);
        }
    }

    private static string Told(GameTestsBuilder builder)
    {
        StringBuilder told = new StringBuilder();
        for (int i = 0; i < builder.Output.Count; i++)
        {
            told.Append(builder.Output.GetText(i)).Append('\n');
        }

        return told.ToString();
    }
}

[System.Text.Json.Serialization.JsonSourceGenerationOptions(PropertyNamingPolicy = System.Text.Json.Serialization.JsonKnownNamingPolicy.CamelCase, IncludeFields = true)]
[System.Text.Json.Serialization.JsonSerializable(typeof(GameTests.Drink))]
internal sealed partial class GameTestsJson : System.Text.Json.Serialization.JsonSerializerContext
{
}
