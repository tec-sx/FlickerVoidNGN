using System;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Frames;

/// <summary>
/// A game in memory that loads a room of the Hero (an animator on the small test body playing Idle, its Mood at a half), a Lantern
/// hung on the Hero's left hand by a socket and a Door with a reach point and a Handle; the Hero's setup has Use.Door, which opens
/// for a second and uses at half a second, and its state tree plays it toward the door its value names, then sets its Mood to 1.
/// </summary>
public sealed class AnimationScenesTestsBuilder
{
    public const string RoomScene = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Hero", "transform": { "position": [0, 0, 0] },
              "animator": { "model": "Body.glb", "skeleton": "Body.slskeleton", "setup": "Hero.slanim", "plays": { "FullBody": "Idle.slclip" }, "parameters": { "Mood": 0.5 } } },
            { "id": "0000000000000002", "name": "Lantern", "transform": { "position": [0, 0, 0] },
              "socket": { "joint": "hand_l", "carrier": "0000000000000001", "offset": [0, -0.1, 0], "rotation": [0, 0, 0, 1] } },
            { "id": "0000000000000003", "name": "Door", "transform": { "position": [1, 0, 0] }, "tags": [ "Interactable.Door" ],
              "reach": { "point": [0, 1.2, 0], "span": 0.5, "face": [0, 0, 1], "twoSided": true, "places": { "Handle": { "position": [0, 1, 0.5], "rotation": [0, 0, 0, 1] } } } }
          ]
        }
        """;

    public const string HeroTree = """
        {
          "keys": [ "Hero.Door" ],
          "states": [
            { "name": "Hero.Use", "tasks": [ { "type": "playTimeline", "timeline": "Use.Door", "toward": "Hero.Door" } ],
              "transitions": [ { "on": "succeeded", "to": "Hero.Done" }, { "on": "failed", "to": "Hero.Failed" }, { "signal": "Signal.Halt", "to": "Hero.Failed" } ] },
            { "name": "Hero.Done", "tasks": [ { "type": "setParameter", "parameter": "Mood", "value": 1 }, { "type": "wait", "seconds": 100 } ] },
            { "name": "Hero.Failed", "tasks": [ { "type": "wait", "seconds": 100 } ] }
          ]
        }
        """;

    public const string Tags = """
        { "tags": [ "Interactable.Door", "Signal.Halt" ] }
        """;

    public const string UseDoor = """
        "Use.Door": {
          "bindings": [ { "name": "Actor", "source": "player" }, { "name": "Door", "source": "target", "accepts": "Interactable.Door" } ],
          "lanes": [
            { "binding": "Actor", "kind": "play", "scope": "FullBody", "clips": [ { "type": "play", "plays": "Open.slclip", "start": 0, "length": 1, "blendIn": 0, "blendOut": 0 } ] },
            { "binding": "Actor", "kind": "events", "events": [ { "name": "Use", "time": 0.5 } ] }
          ]
        }
        """;

    public const ulong Hero = 1;
    public const ulong Lantern = 2;
    public const ulong Door = 3;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    public AnimationScenesTestsBuilder WithScene(string path, string json)
    {
        Files.Add(path, json);
        return this;
    }

    public AnimationScenesTestsBuilder WithTree(string json)
    {
        Files.Add("Trees/Hero.slstates", json);
        return this;
    }

    public Game Build()
    {
        return Build("Scenes/Room.slscene");
    }

    public Game Build(string startScene)
    {
        if (!Files.Exists("Scenes/Room.slscene"))
        {
            Files.Add("Scenes/Room.slscene", RoomScene);
        }

        if (!Files.Exists("Trees/Hero.slstates"))
        {
            Files.Add("Trees/Hero.slstates", HeroTree);
        }

        Files.Add("Tags.sltags", Tags);
        Files.Add(Rig.GetPath(AnimationManagerTestsBuilder.Body), RigBytes());
        Files.Add(AnimationManagerTestsBuilder.BodySkeleton, AnimationManagerTestsBuilder.BodySkeletonJson());
        string timelines = ",\n  \"timelines\": { " + UseDoor + " }";
        Files.Add("Hero.slanim", AnimationManagerTestsBuilder.LayeredSetupJson(AnimationManagerTestsBuilder.BodySkeleton, timelines));
        ClipOptions once = new ClipOptions();
        once.RootMotion = RootMotionMode.None;
        once.Loop = false;
        Clip idle = new ClipCompressorTestsBuilder().WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f).Build();
        Clip open = new ClipCompressorTestsBuilder().WithFrames(31).WithSwing("arm_l", Vector3.UnitY, 0.5f, 1).WithOptions(once).Build();
        Files.Add("Idle.slclip" + AnimationLibrary.BuiltClipSuffix, ClipBytes(idle));
        Files.Add("Open.slclip" + AnimationLibrary.BuiltClipSuffix, ClipBytes(open));
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.TagsFile = "Tags.sltags";
        options.StartScene = startScene;
        options.Saves = SavesFolder;
        options.Seed = 7;
        return Game.Create(options);
    }

    public static Entity Find(Game game, ulong id)
    {
        return game.Names.Find(new EntityId(id));
    }

    /// <summary>Gives the hero its state tree, the door its value names.</summary>
    public static void StartHero(Game game)
    {
        Entity hero = Find(game, Hero);
        Entity door = Find(game, Door);
        StateTree tree = game.Behaviour.LoadTree("Trees/Hero.slstates");
        Tag key = game.Tags.Get("Hero.Door");
        game.Behaviour.Add(hero, tree);
        game.Behaviour.SetValue(hero, key, BehaviourValue.From(door));
    }

    /// <summary>Every line logged, one after another.</summary>
    public string Told()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            text.Append(Output.GetText(i));
            text.Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Frames of 1/60 s for the seconds given, counting the uses the timelines told of.</summary>
    public static int Run(Game game, float seconds)
    {
        int frames = (int)MathF.Round(seconds * 60);
        int used = 0;
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
            used += game.Animation.Timelines.Used.Length;
        }

        return used;
    }

    /// <summary>Frames of 1/60 s until the agent is in the state, at most the seconds given; the seconds it took, or -1.</summary>
    public static float RunUntilIn(Game game, Entity agent, string state, float most)
    {
        Tag tag = game.Tags.Get(state);
        int frames = (int)MathF.Round(most * 60);
        for (int i = 1; i <= frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
            if (game.Behaviour.IsIn(agent, tag))
            {
                return i / 60f;
            }
        }

        return -1;
    }

    private static byte[] RigBytes()
    {
        using MemoryStream stream = new MemoryStream();
        RigFile.Write(AnimationManagerTestsBuilder.BodyRig(), stream);
        return stream.ToArray();
    }

    private static byte[] ClipBytes(Clip clip)
    {
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);
        return stream.ToArray();
    }
}
