using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Acts.Placing;
using Straylight.Extensions.Character;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Animation.Clips;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Tests.Clips;
using Straylight.Framework.Animation.Tests.Frames;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Timelines;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Acts.Tests;

/// <summary>
/// A game with the Acts extension and no GPU, run in frames of a sixtieth of a second on a floor of 16 by 16 m: people of the small test
/// body, who walk at 1.5 m a second and play Idle, and the acts a test adds. Its clips: Idle, Give and Take, a second each. Disposing it
/// fails the test on any error logged.
/// </summary>
public sealed class ActTableTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;
    public const string Act = "Acts/Test.slact";
    public const string Ada = "00000000000000a1";
    public const string Bram = "00000000000000a2";
    public const string Cato = "00000000000000a3";
    public const string Daan = "00000000000000a4";
    public const string Crate = "00000000000000c1";

    private readonly List<string> _entities = new List<string>();
    private readonly AnimationManagerTestsBuilder _animation = new AnimationManagerTestsBuilder();
    private Game? _game;
    private bool _allowsProblems;
    private PropsExtension? _props;

    public ActTableTestsBuilder()
    {
        AnimationManagerTestsBuilder animation = _animation;
        ClipOptions once = new ClipOptions();
        once.RootMotion = RootMotionMode.None;
        once.Loop = false;
        animation.WithRig("Person.glb", AnimationManagerTestsBuilder.BodyRig());
        animation.WithFile("Person.slskeleton", AnimationManagerTestsBuilder.BodySkeletonJson());
        animation.WithFile("Person.slanim", AnimationManagerTestsBuilder.LayeredSetupJson("Person.slskeleton"));
        animation.WithFile("Person.slcharacter", "{ \"skeleton\": \"Person.slskeleton\", \"setup\": \"Person.slanim\", \"parts\": { \"Body\": { \"kind\": \"skin\", \"mesh\": \"Person.glb\" } }, \"ik\": { \"limbs\": { \"Arm.Right\": { \"root\": \"spine\", \"end\": \"hand_r\" } } } }");
        animation.WithClip("Idle.slclip", clip => clip.WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f));
        animation.WithClip("Give.slclip", clip => clip.WithFrames(31).WithSwing("arm_r", Vector3.UnitY, 0.5f, 1).WithOptions(once));
        animation.WithClip("Take.slclip", clip => clip.WithFrames(31).WithSwing("arm_l", Vector3.UnitY, 0.5f, 1).WithOptions(once));
        WithEntity("{ \"id\": \"0000000000000001\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [8, 1, 8] } } }");
    }

    public MemoryFileSource Files => _animation.Files;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(256, 32768);

    public ActsExtension Extension { get; } = new ActsExtension();

    public List<ActEvent> Told { get; } = new List<ActEvent>();

    public Game Game => _game!;

    public ActTable Acts => Extension.Acts;

    public PropTable Props => _props!.Props;

    public MoverTable Movers => _game!.Navigation.Movers;

    /// <summary>An act of a Lead and an Other half a metre before and behind the spot between them, looking at each other, with the fields and the version's parts given.</summary>
    public static string Pair(string enter = "", string version = "", string fields = "", string roles = "")
    {
        return "{ \"roles\": [ { \"name\": \"Lead\" }, { \"name\": \"Other\" }" + roles + " ], " + fields + "\"versions\": [ " + PairVersion("Usual", enter, version) + " ] }";
    }

    public static string PairVersion(string name, string enter = "", string version = "", string marks = "")
    {
        if (enter.Length == 0)
        {
            enter = Play("Lead", "Give.slclip") + ", " + Play("Other", "Take.slclip");
        }

        return "{ \"name\": \"" + name + "\", \"marks\": { \"Lead\": { \"at\": [0, -0.5] }, \"Other\": { \"at\": [0, 0.5], \"facing\": 180 }" + marks + " }, \"enter\": { \"lanes\": [ " + enter + " ] }" + version + " }";
    }

    public static string Play(string role, string clip, float length = 1)
    {
        return "{ \"binding\": \"" + role + "\", \"kind\": \"play\", \"scope\": \"FullBody\", \"clips\": [ { \"type\": \"play\", \"plays\": \"" + clip + "\", \"start\": 0, \"length\": " + Text(length) + " } ] }";
    }

    public static string Events(string role, string events)
    {
        return "{ \"binding\": \"" + role + "\", \"kind\": \"events\", \"events\": [ " + events + " ] }";
    }

    public static string Part(string name, params string[] lanes)
    {
        return ", \"" + name + "\": { \"lanes\": [ " + string.Join(", ", lanes) + " ] }";
    }

    public ActTableTestsBuilder WithAct(string json, string path = Act)
    {
        Files.Add(path, json);
        return this;
    }

    public ActTableTestsBuilder WithPerson(string id, Vector3 feet, string name = "Person", string more = "", float scale = 1, float yaw = 0, float speed = 1.5f)
    {
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(yaw));
        string rotation = "[0, " + Text(turn.Y) + ", 0, " + Text(turn.W) + "]";
        string size = "[" + Text(scale) + ", " + Text(scale) + ", " + Text(scale) + "]";
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"" + name + "\", \"transform\": { \"position\": " + Text(feet) + ", \"rotation\": " + rotation + ", \"scale\": " + size + " }, \"animator\": { \"actor\": \"Person.slcharacter\", \"plays\": { \"FullBody\": \"Idle.slclip\" } }, \"mover\": { \"speed\": " + Text(speed) + " }" + more + " }");
    }

    public ActTableTestsBuilder WithBox(Vector3 middle, Vector3 half, string id = "0000000000000002", string more = "")
    {
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Box\", \"transform\": { \"position\": " + Text(middle) + " }, \"rigidBody\": { \"shape\": { \"box\": " + Text(half) + " } }" + more + " }");
    }

    /// <summary>A loose crate of the Props extension, half a metre wide, which is listed too.</summary>
    public ActTableTestsBuilder WithCrate(Vector3 place, float mass = 14)
    {
        _props = new PropsExtension();
        Files.Add(PropsExtension.Folder + "Matter.slmatter", "{ \"matter\": [ { \"name\": \"Wood\", \"density\": 600, \"breakSpeed\": 6 } ] }");
        Files.Add("Crate.slprop", "{ \"matter\": \"Wood\", \"body\": \"loose\", \"mass\": " + Text(mass) + ", \"parts\": [ { \"id\": 1, \"box\": [0.5, 0.5, 0.5] } ] }");
        return WithEntity("{ \"id\": \"" + Crate + "\", \"name\": \"Crate\", \"transform\": { \"position\": " + Text(place) + " }, \"prop\": { \"file\": \"Crate.slprop\" } }");
    }

    public ActTableTestsBuilder WithEntity(string entry)
    {
        _entities.Add(entry);
        return this;
    }

    public ActTableTestsBuilder AllowingProblems()
    {
        _allowsProblems = true;
        return this;
    }

    public ActTableTestsBuilder Build()
    {
        Files.Add("Start.slscene", "{ \"entities\": [ " + string.Join(", ", _entities) + " ] }");
        Files.Add("Tags.sltags", "{ \"tags\": [ \"Act\", \"Act.Test\", \"Person\", \"Person.Porter\", \"Posture\", \"Posture.Seated\" ] }");
        GameOptions options = new GameOptions();
        options.TagsFile = "Tags.sltags";
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Presentation = false;
        options.Seed = 3;
        options.Navigation.CellSize = 0.15f;
        options.Navigation.WalkerRadius = 0.25f;
        options.Saves = new MemoryFileSource("saves");
        options.Modules = _props is null ? new GameModule[] { new CharacterExtension(), Extension } : new GameModule[] { new CharacterExtension(), Extension, _props };
        options.StartScene = "Start.slscene";
        options.StartPlaying = true;
        _game = Game.Create(options);
        Run(0.5f);
        return this;
    }

    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            Frame();
            foreach (ActEvent told in Acts.Events)
            {
                Told.Add(told);
            }
        }
    }

    public void Frame()
    {
        _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
        _game.RunFrame();
    }

    /// <summary>Runs until the act is in the state, a minute at most.</summary>
    public void RunTo(int run, ActStateType state)
    {
        for (int i = 0; i < 3600 && Acts.GetState(run) != state; i++)
        {
            Run();
        }

        Acts.GetState(run).Should().Be(state);
    }

    public int Start(string lead = Ada, string target = Bram, string act = Act, IReadOnlyDictionary<string, Entity>? given = null)
    {
        return Acts.Start(act, Find(lead), Find(target), given);
    }

    /// <summary>What it says of an act that does not start.</summary>
    public string Refuse(string lead = Ada, string target = Bram, IReadOnlyDictionary<string, Entity>? given = null)
    {
        ActRefusal why;
        Acts.CanStart(Act, Find(lead), Find(target), given, out why).Should().BeFalse();
        return why.Describe(Extension.Library.Find(Act), _game!.Names);
    }

    public bool WasTold(ActEventType type)
    {
        return Told.Exists(told => told.Type == type);
    }

    /// <summary>What plays in the lead's timeline now, empty for nothing.</summary>
    public string Playing(string lead = Ada)
    {
        TimelinePlay? play = _game!.Animation.Timelines.Find(Find(lead));
        return play is null ? string.Empty : play.Timeline.Name;
    }

    public Vector3 Place(string id)
    {
        return _game!.Transforms.GetWorldPosition(Find(id));
    }

    public Vector3 Ahead(string id)
    {
        return Vector3.Transform(Vector3.UnitZ, _game!.Transforms.GetWorldRotation(Find(id)));
    }

    public bool Has(string id, string tag)
    {
        return _game!.EntityTags.Has(Find(id), _game.Tags.Get(tag));
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    /// <summary>Whether a condition holds as a rule asks it.</summary>
    public bool Ask(string condition, string by, string target)
    {
        using JsonDocument document = JsonDocument.Parse(condition);
        Condition read = _game!.Rules.ReadCondition(document.RootElement);
        return read.Evaluate(new RuleContext(Find(by), Find(target), _game.Facts, _game.EntityTags, _game.Entities));
    }

    /// <summary>What a condition says when it fails, once it was asked.</summary>
    public string AskWhy(string condition, string by, string target)
    {
        using JsonDocument document = JsonDocument.Parse(condition);
        Condition read = _game!.Rules.ReadCondition(document.RootElement);
        read.Evaluate(new RuleContext(Find(by), Find(target), _game.Facts, _game.EntityTags, _game.Entities));
        return read.FailureText.Text;
    }

    /// <summary>Where somebody looks, from their own place and facing.</summary>
    public bool TryGetLook(string id, out Vector3 place)
    {
        RigTarget target;
        bool looks = _game!.Animation.Animators.GetInstance(Find(id))!.Inputs.TryGetTarget(AnimationTargets.Look, out target);
        place = target.Position;
        return looks;
    }

    public void Do(string effect, string by, string target)
    {
        using JsonDocument document = JsonDocument.Parse(effect);
        Effect read = _game!.Rules.ReadEffect(document.RootElement);
        read.Apply(new RuleContext(Find(by), Find(target), _game.Facts, _game.EntityTags, _game.Entities));
    }

    public void Save()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run();
    }

    public void LoadSaved()
    {
        string problem;
        _game!.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
    }

    public string ToldProblems()
    {
        List<string> lines = new List<string>();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                lines.Add(new string(Output.GetText(i)));
            }
        }

        return string.Join('\n', lines);
    }

    public void Dispose()
    {
        _game?.Dispose();
        _animation.Dispose();
        if (!_allowsProblems)
        {
            ToldProblems().Should().BeEmpty();
        }
    }

    private static string Text(float value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string Text(Vector3 value)
    {
        return "[" + Text(value.X) + ", " + Text(value.Y) + ", " + Text(value.Z) + "]";
    }
}
