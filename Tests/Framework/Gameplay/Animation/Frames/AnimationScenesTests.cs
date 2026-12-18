using System;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Gameplay.Animation.Tests.Frames;

/// <summary>Animators, sockets and reaches read from scenes and written back, the state tree tasks, the rules' effect, and saves.</summary>
public sealed class AnimationScenesTests
{
    private const float Frame = 1 / 60f;

    [Fact]
    public void TheRoomsEntriesMakeAnAnimatorASocketAndAReach()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity lantern = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Lantern);
        Entity door = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Door);

        AnimatorDescription description = game.Animation.Animators.GetDescription(hero);
        game.Animation.Reaches.TryGet(door, out ReachPoint point).Should().BeTrue();

        description.Model.Should().Be("Body.glb");
        description.Setup.Should().Be("Hero.slanim");
        description.Plays[AnimatorDescription.FullBody].Should().Be("Idle.slclip");
        game.Animation.Animators.GetParameter(hero, "Mood").Should().Be(0.5f);
        game.Animation.Sockets.GetCarrier(lantern).Should().Be(hero);
        game.Animation.Sockets.GetJoint(lantern).Should().Be("hand_l");
        game.Animation.Sockets.GetOffset(lantern).Should().Be(new Vector3(0, -0.1f, 0));
        point.Point.Should().Be(new Vector3(0, 1.2f, 0));
        point.Span.Should().Be(0.5f);
        point.TwoSided.Should().BeTrue();
        game.Animation.Timelines.TryPlace(door, "Handle", out AnimationTarget handle).Should().BeTrue();
        handle.Position.Should().BeApproximately(new Vector3(1, 1, 0.5f), 1e-5f);
    }

    [Fact]
    public void AnAnimatorsFilesArePickedAmongTheirKind()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        ComponentKind animator = game.Components.Find("animator")!;

        string[] actor;
        string[] setup;
        string[] skeleton;
        animator.TryGetFiles("actor", out actor).Should().BeTrue();
        animator.TryGetFiles("setup", out setup).Should().BeTrue("the old inspector picked an animator's setup among the setups");
        animator.TryGetFiles("skeleton", out skeleton).Should().BeTrue();

        actor.Should().Contain(".slactor");
        setup.Should().Equal(".slanim");
        skeleton.Should().Equal(".slskeleton");
    }

    [Fact]
    public void AWrittenSceneReadsBackTheSame()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();

        game.Scenes.Save(game.Scenes.Main!, "Scenes/Written.slscene");
        using Stream stream = builder.Files.OpenRead("Scenes/Written.slscene");
        using StreamReader reader = new StreamReader(stream, Encoding.UTF8);
        string written = reader.ReadToEnd();

        written.Should().Contain("\"animator\":{\"actor\":\"\",\"setup\":\"Hero.slanim\",\"skeleton\":\"Body.slskeleton\",\"model\":\"Body.glb\",\"plays\":{\"FullBody\":\"Idle.slclip\"},\"motions\":[],\"fade\":0.2,\"speed\":1,\"measureMotion\":true,\"parameters\":{\"Mood\":0.5}}");
        written.Should().Contain("\"socket\":{\"joint\":\"hand_l\",\"carrier\":\"0000000000000001\",\"offset\":[0,-0.1,0],\"rotation\":[0,0,0,1]}");
        written.Should().Contain("\"reach\":{\"point\":[0,1.2,0],\"span\":0.5,\"face\":[0,0,1],\"twoSided\":true,\"places\":{\"Handle\":{\"position\":[0,1,0.5],\"rotation\":[0,0,0,1]}}}");
    }

    [Fact]
    public void EntriesThatCannotBeReadAreToldAndLeftOut()
    {
        string scene = """
            {
              "entities": [
                { "id": "0000000000000001", "name": "Bad", "transform": { "position": [0, 0, 0] }, "animator": { "setup": "Hero.slanim" }, "socket": { "carrier": "0000000000000001" } },
                { "id": "0000000000000002", "name": "Worse", "transform": { "position": [0, 0, 0] }, "animator": 3, "socket": { "joint": "hand_l", "carrier": "00000000000000ff" }, "reach": [] }
              ]
            }
            """;
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder().WithScene("Scenes/Bad.slscene", scene);
        using Game game = builder.Build("Scenes/Bad.slscene");

        string told = builder.Told();
        told.Should().Contain("its animator names no actor and no model.");
        told.Should().Contain("its animator is not an object.");
        told.Should().Contain("its socket names no joint.");
        told.Should().Contain("its socket's carrier 00000000000000ff is not loaded.");
        told.Should().Contain("its reach is not an object.");
        game.Animation.Animators.Count.Should().Be(0);
        game.Animation.Sockets.Count.Should().Be(0);
    }

    [Fact]
    public void ASocketHangsWhatItCarriesOnTheCarriersJoint()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity lantern = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Lantern);

        AnimationScenesTestsBuilder.Run(game, 0.2f);

        game.Animation.Animators.TryGetJoint(hero, "hand_l", out Vector3 hand, out Quaternion turn).Should().BeTrue();
        Vector3 hung = hand + Vector3.Transform(new Vector3(0, -0.1f, 0), turn);
        game.Transforms.GetWorldPosition(lantern).Should().BeApproximately(hung, 1e-4f);
    }

    [Fact]
    public void AStateTreePlaysTheTimelineTowardItsValueThenSetsAParameter()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity door = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Door);
        AnimationScenesTestsBuilder.StartHero(game);

        AnimationScenesTestsBuilder.Run(game, 0.1f);
        TimelinePlay? playing = game.Animation.Timelines.Find(hero);
        Entity toward = playing!.Entities[1];
        float seconds = AnimationScenesTestsBuilder.RunUntilIn(game, hero, "Hero.Done", 2);
        AnimationScenesTestsBuilder.Run(game, Frame);

        toward.Should().Be(door);
        seconds.Should().BeGreaterThan(0.8f, "it waits for the second the timeline lasts");
        game.Animation.Timelines.GetStatus(hero, "Use.Door").Should().Be(TimelineStatusType.Ended);
        game.Animation.Animators.GetParameter(hero, "Mood").Should().Be(1);
    }

    [Fact]
    public void ATimelineThatWontPlayFailsTheTask()
    {
        string tree = AnimationScenesTestsBuilder.HeroTree.Replace("\"timeline\": \"Use.Door\"", "\"timeline\": \"Use.Nothing\"", StringComparison.Ordinal);
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder().WithTree(tree);
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        AnimationScenesTestsBuilder.StartHero(game);

        float seconds = AnimationScenesTestsBuilder.RunUntilIn(game, hero, "Hero.Failed", 1);

        seconds.Should().BeGreaterThan(0);
        game.Animation.Timelines.GetStatus(hero, "Use.Nothing").Should().Be(TimelineStatusType.Refused);
    }

    [Fact]
    public void LeavingTheStateCutsTheTimeline()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        AnimationScenesTestsBuilder.StartHero(game);
        AnimationScenesTestsBuilder.Run(game, 0.2f);

        game.Behaviour.Signal(hero, game.Tags.Get("Signal.Halt"));
        int used = AnimationScenesTestsBuilder.Run(game, 1);

        game.Behaviour.IsIn(hero, game.Tags.Get("Hero.Failed")).Should().BeTrue();
        game.Animation.Timelines.GetStatus(hero, "Use.Door").Should().Be(TimelineStatusType.Cut);
        game.Animation.Timelines.Find(hero).Should().BeNull();
        used.Should().Be(0, "it was cut before its use");
    }

    [Fact]
    public void ThePlayTimelineEffectPlaysOnWhoeverActsTowardWhatIsActedOn()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity door = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Door);
        Effect play = Effect(game, """{ "type": "playTimeline", "timeline": "Use.Door" }""");
        Effect played = Effect(game, """{ "type": "playTimeline", "timeline": "Use.Door", "on": "target" }""");
        AnimationScenesTestsBuilder.Run(game, Frame);

        play.Apply(new RuleContext(hero, door, game.Facts, game.EntityTags, game.Entities));
        AnimationScenesTestsBuilder.Run(game, Frame);
        Entity first = game.Animation.Timelines.Find(hero)!.Entities[1];
        game.Animation.Timelines.Stop(hero);
        played.Apply(new RuleContext(door, hero, game.Facts, game.EntityTags, game.Entities));
        AnimationScenesTestsBuilder.Run(game, Frame);

        first.Should().Be(door);
        game.Animation.Timelines.Find(hero)!.Entities[1].Should().Be(door, "the target plays it toward the instigator");
    }

    [Fact]
    public void ASaveLaidBackPlaysOnTheTimelineAndKeepsTheParameters()
    {
        AnimationScenesTestsBuilder builder = new AnimationScenesTestsBuilder();
        using Game game = builder.Build();
        Entity hero = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity door = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Door);
        Effect play = Effect(game, """{ "type": "playTimeline", "timeline": "Use.Door" }""");
        AnimationScenesTestsBuilder.Run(game, Frame);
        play.Apply(new RuleContext(hero, door, game.Facts, game.EntityTags, game.Entities));
        AnimationScenesTestsBuilder.Run(game, 0.3f);
        game.Animation.Animators.SetParameter(hero, "Speed", 2);
        game.Saves.Write("Quick", SaveKindType.Quick);
        AnimationScenesTestsBuilder.Run(game, Frame);
        float time = game.Animation.Timelines.Find(hero)!.Time;
        int usedBefore = AnimationScenesTestsBuilder.Run(game, 1);

        game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        AnimationScenesTestsBuilder.Run(game, Frame);
        Entity loaded = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Hero);
        Entity loadedDoor = AnimationScenesTestsBuilder.Find(game, AnimationScenesTestsBuilder.Door);
        AnimationScenesTestsBuilder.Run(game, Frame);
        TimelinePlay? laidBack = game.Animation.Timelines.Find(loaded);
        float timeAfter = laidBack!.Time;
        Entity toward = laidBack.Entities[1];
        int usedAfter = AnimationScenesTestsBuilder.Run(game, 1);

        usedBefore.Should().Be(1);
        timeAfter.Should().BeApproximately(time + Frame, 1e-3f, "it plays on in the first frame after the load, as the save was written at the end of a frame");
        toward.Should().Be(loadedDoor);
        usedAfter.Should().Be(1, "it plays on to its use from where it was saved");
        game.Animation.Animators.GetParameter(loaded, "Speed").Should().Be(2);
        game.Animation.Animators.GetParameter(loaded, "Mood").Should().Be(0.5f);
    }

    private static Effect Effect(Game game, string json)
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);
        return game.Rules.ReadEffect(document.RootElement);
    }
}
