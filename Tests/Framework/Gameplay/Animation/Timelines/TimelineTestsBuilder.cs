using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Frames;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Tests.Timelines;

/// <summary>
/// An Animation Manager playing two characters of the test body on a setup of FullBody under UpperBody with the timelines added:
/// the Hero at the origin and the Innkeeper two metres along Z, beside a Door entity a metre along X whose reach row has a Handle
/// place a metre up and half a metre along Z of it, and a Key. The Hero's animator plays Idle in FullBody unless a machine is
/// added. Its clips: Idle loops for a second; Reach (half a second), Open (a second) and Swing (a second) play once. With a reach,
/// the Hero reaches with its left arm from its spine (1.3 m up) to its left hand, a limb 0.78 m long, by a limbIk node after the
/// layers. Timelines are JSON, as setups hold them.
/// </summary>
internal sealed class TimelineTestsBuilder : IDisposable
{
    public const string Setup = "Timelines.slanim";

    public const string Name = "Use.Door";

    public const string Limb = "Arm.Left";

    public const ulong HeroId = 1;

    public const ulong InnkeeperId = 2;

    public const ulong DoorId = 3;

    public const ulong KeyId = 4;

    private const string Character = "Hero.slcharacter";

    private const string ScaledBody = "Scaled.glb";

    private const string ScaledSkeleton = "Scaled.slskeleton";

    private readonly AnimationManagerTestsBuilder _manager = new AnimationManagerTestsBuilder();
    private readonly List<string> _timelines = new List<string>();
    private readonly List<TimelineEndedEvent> _ended = new List<TimelineEndedEvent>();
    private readonly List<TimelineUsedEvent> _used = new List<TimelineUsedEvent>();
    private readonly List<AnimationSound> _sounds = new List<AnimationSound>();
    private readonly List<AnimationEvent> _events = new List<AnimationEvent>();
    private readonly AnimatorDescription _animator = new AnimatorDescription();
    private ReachPoint _point;
    private float _scale = 1;
    private bool _reaches;
    private bool _machine;
    private Action<AnimationTypes>? _register;
    private Entity _hero = Entity.None;
    private Entity _innkeeper = Entity.None;

    public TimelineTestsBuilder()
    {
        ClipOptions once = new ClipOptions();
        once.RootMotion = RootMotionMode.None;
        once.Loop = false;
        _manager.WithClip("Idle.slclip", clip => clip.WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f));
        _manager.WithClip("Reach.slclip", clip => clip.WithFrames(16).WithHeld("arm_l", Vector3.UnitZ, 0.5f).WithOptions(once));
        _manager.WithClip("Open.slclip", clip => clip.WithFrames(31).WithSwing("arm_l", Vector3.UnitY, 0.5f, 1).WithOptions(once));
        _manager.WithClip("Swing.slclip", clip => clip.WithFrames(31).WithSwing("spine", Vector3.UnitY, 0.5f, 1).WithOptions(once));
        string[] tags = new string[] { "Interactable.Door.Locked.Cellar", "Interactable.Pickup", "Interactable.Button", "Use.Door", "Door.Pushed" };
        for (int index = 0; index < tags.Length; index++)
        {
            _manager.Tags.Declare(tags[index]);
        }

        _animator.Setup = Setup;
        _animator.Skeleton = AnimationManagerTestsBuilder.BodySkeleton;
        _animator.Model = AnimationManagerTestsBuilder.Body;
        _animator.Plays[AnimatorDescription.FullBody] = "Idle.slclip";
        Door = _manager.Place(AnimationManagerTestsBuilder.At(new Vector3(1, 0, 0), Quaternion.Identity), DoorId);
        Key = _manager.Place(AnimationManagerTestsBuilder.At(new Vector3(5, 0, 5), Quaternion.Identity), KeyId);
    }

    public AnimationManagerTestsBuilder Manager
    {
        get
        {
            return _manager;
        }
    }

    public AnimationManager Animation
    {
        get
        {
            return _manager.Animation;
        }
    }

    public TimelinePlayer Timelines
    {
        get
        {
            return _manager.Animation.Timelines;
        }
    }

    public Entity Hero
    {
        get
        {
            return _hero;
        }
    }

    public Entity Innkeeper
    {
        get
        {
            return _innkeeper;
        }
    }

    public Entity Door { get; }

    public Entity Key { get; }

    public PoseGraphInstance HeroInstance
    {
        get
        {
            return Find(_hero).Instance;
        }
    }

    public PoseGraphInstance InnkeeperInstance
    {
        get
        {
            return Find(_innkeeper).Instance;
        }
    }

    public IReadOnlyList<TimelineEndedEvent> Ended
    {
        get
        {
            return _ended;
        }
    }

    public IReadOnlyList<TimelineUsedEvent> Used
    {
        get
        {
            return _used;
        }
    }

    public IReadOnlyList<AnimationSound> Sounds
    {
        get
        {
            return _sounds;
        }
    }

    public IReadOnlyList<AnimationEvent> Events
    {
        get
        {
            return _events;
        }
    }

    /// <summary>
    /// A timeline with the Hero as its player and the Door as its target (accepting <paramref name="accepts"/> when it names a
    /// tag), the Innkeeper and the Key named by their ids, the fields (as <c>"atEnd": "hold"</c>) and the lanes added.
    /// </summary>
    public static string TimelineOf(string accepts, string fields, params string[] lanes)
    {
        StringBuilder json = new StringBuilder();
        json.Append("{ \"bindings\": [ { \"name\": \"Actor\", \"source\": \"player\" }, { \"name\": \"Door\", \"source\": \"target\"");
        if (accepts.Length > 0)
        {
            json.Append(", \"accepts\": ").Append(Quote(accepts));
        }

        json.Append(" }, { \"name\": \"Innkeeper\", \"source\": \"named\", \"entity\": ").Append(Quote(Id(InnkeeperId))).Append(" }");
        json.Append(", { \"name\": \"Key\", \"source\": \"named\", \"entity\": ").Append(Quote(Id(KeyId))).Append(" } ]");
        json.Append(", \"lanes\": [ ").Append(string.Join(", ", lanes)).Append(" ]");
        if (fields.Length > 0)
        {
            json.Append(", ").Append(fields);
        }

        json.Append(" }");
        return json.ToString();
    }

    public static string Timeline(params string[] lanes)
    {
        return TimelineOf("", "", lanes);
    }

    public static string PlayLane(string binding, params string[] clips)
    {
        return "{ \"binding\": " + Quote(binding) + ", \"kind\": \"play\", \"scope\": \"FullBody\", \"clips\": [ " + string.Join(", ", clips) + " ] }";
    }

    public static string Plays(string path, float start, float length, float blend = 0)
    {
        return "{ \"type\": \"play\", \"plays\": " + Quote(path) + Times(start, length) + ", \"blendIn\": " + Number(blend) + ", \"blendOut\": " + Number(blend) + " }";
    }

    public static string EventLane(string binding, params string[] events)
    {
        return "{ \"binding\": " + Quote(binding) + ", \"kind\": \"events\", \"events\": [ " + string.Join(", ", events) + " ] }";
    }

    /// <summary>An event of a lane at its time, the rules' effects (as JSON) applied by the player to the lane's entity as it passes.</summary>
    public static string Event(string name, float time, params string[] effects)
    {
        return "{ \"name\": " + Quote(name) + ", \"time\": " + Number(time) + ", \"effects\": [ " + string.Join(", ", effects) + " ] }";
    }

    public static string Lane(string binding, string kind, params string[] clips)
    {
        return "{ \"binding\": " + Quote(binding) + ", \"kind\": " + Quote(kind) + ", \"clips\": [ " + string.Join(", ", clips) + " ] }";
    }

    /// <summary>A clip of a kind other than play, lasting from <paramref name="start"/> for <paramref name="length"/>, with its own fields.</summary>
    public static string Clip(string type, float start, float length, string fields)
    {
        return "{ \"type\": " + Quote(type) + Times(start, length) + ", " + fields + " }";
    }

    /// <summary>A place on a binding's entity, as a clip's target or a stance's.</summary>
    public static string Place(string binding, string place)
    {
        return "{ \"binding\": " + Quote(binding) + ", \"place\": " + Quote(place) + " }";
    }

    public static string Quote(string text)
    {
        return "\"" + text + "\"";
    }

    public static string Number(float value)
    {
        return AnimationManagerTestsBuilder.Number(value);
    }

    public static string Id(ulong id)
    {
        EntityId entity = new EntityId(id);
        return entity.ToString();
    }

    /// <summary>The timeline's JSON read as a setup reads it, which must read without problems.</summary>
    public static TimelineFile ReadTimeline(string json, TagRegistry? tags = null)
    {
        TagRegistry registry = tags ?? new TagRegistry();
        registry.Declare("Interactable.Door");
        AnimationReader reader = AnimationTestFiles.CreateReader(registry);
        using JsonDocument document = JsonDocument.Parse(json);
        TimelineFile file = new TimelineFile();
        file.Read(document.RootElement, reader);
        reader.Problems.Should().BeEmpty();
        return file;
    }

    public TimelineTestsBuilder WithTimeline(string name, string json)
    {
        _timelines.Add(Quote(name) + ": " + json);
        return this;
    }

    /// <summary>The Hero reaches with its left arm (<see cref="Limb"/>), from its spine to its left hand, by a limbIk node after the layers.</summary>
    public TimelineTestsBuilder WithReach()
    {
        _reaches = true;
        return this;
    }

    /// <summary>
    /// The Hero drawn at <paramref name="scale"/>, its body's skeleton in units that many times smaller so it stands as tall, at
    /// rest (no clip plays on it).
    /// </summary>
    public TimelineTestsBuilder WithScale(float scale)
    {
        _scale = scale;
        float units = 1 / scale;
        _manager.WithRig(ScaledBody, ScaledRig(units));
        _manager.WithFile(ScaledSkeleton, AnimationManagerTestsBuilder.BodySkeletonJson(units));
        _animator.Model = ScaledBody;
        _animator.Skeleton = ScaledSkeleton;
        _animator.Plays.Clear();
        return this;
    }

    /// <summary>Has the Door used at <paramref name="point"/>, kept beside its Handle in its reach row.</summary>
    public TimelineTestsBuilder WithReachPoint(ReachPoint point)
    {
        _point = point;
        return this;
    }

    /// <summary>Registers kinds of an extension, such as a timeline block, as the animation is made, before any file is read.</summary>
    public TimelineTestsBuilder WithTypes(Action<AnimationTypes> register)
    {
        _register = register;
        return this;
    }

    /// <summary>A machine of one state playing Idle into FullBody, in place of the animator.</summary>
    public TimelineTestsBuilder WithMachine()
    {
        _machine = true;
        _animator.Plays.Clear();
        return this;
    }

    /// <summary>Stands the Hero at <paramref name="position"/>, turned by <paramref name="rotation"/>.</summary>
    public void Place(Vector3 position, Quaternion rotation)
    {
        Transform place = AnimationManagerTestsBuilder.At(position, rotation, _scale);
        _manager.Transforms.SetLocal(_hero, place);
    }

    public TimelineTestsBuilder Build()
    {
        if (_reaches)
        {
            string character = "{ \"skeleton\": " + Quote(_animator.Skeleton) + ", \"ik\": { \"limbs\": { " + Quote(Limb) + ": { \"root\": \"spine\", \"end\": \"hand_l\" } } } }";
            _manager.WithFile(Character, character);
            _animator.Character = Character;
        }

        _manager.WithFile(Setup, SetupJson());
        _manager.Build();
        _register?.Invoke(Animation.Types);
        _hero = _manager.Character(_animator, AnimationManagerTestsBuilder.At(Vector3.Zero, Quaternion.Identity, _scale), HeroId);
        AnimatorDescription innkeeper = new AnimatorDescription();
        innkeeper.Setup = Setup;
        innkeeper.Skeleton = AnimationManagerTestsBuilder.BodySkeleton;
        innkeeper.Model = AnimationManagerTestsBuilder.Body;
        innkeeper.Plays[AnimatorDescription.FullBody] = "Idle.slclip";
        _innkeeper = _manager.Character(innkeeper, AnimationManagerTestsBuilder.At(new Vector3(0, 0, 2), Quaternion.Identity), InnkeeperId);
        ReachPlace handle = new ReachPlace();
        handle.Name = "Handle";
        handle.Position = new Vector3(0, 1, 0.5f);
        handle.Rotation = Quaternion.Identity;
        Animation.Reaches.Add(Door, in _point, new ReachPlace[] { handle });
        Play(1 / 30f);
        return this;
    }

    /// <summary>Writes the setup again with the timelines added since it was built and tells of it as changed, as an edit saved does.</summary>
    public void ChangeSetup()
    {
        _manager.Files.Change(Setup, SetupJson());
        _manager.NotifyChanged(Setup);
    }

    /// <summary>Plays the timeline on the Hero toward the Door from the next frame.</summary>
    public void Start(string name = Name)
    {
        Timelines.Play(_hero, name, Door);
    }

    /// <summary>Frames as a game runs them, keeping what each one told of: events, sounds, uses and ends.</summary>
    public void Play(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _manager.Frame(seconds);
            _events.AddRange(Animation.Events);
            _sounds.AddRange(Timelines.Sounds);
            _used.AddRange(Timelines.Used);
            _ended.AddRange(Timelines.Ended);
        }
    }

    /// <summary>Frames as a game runs them, keeping nothing they told of, so that what they allocate is the animation's own.</summary>
    public void Run(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            _manager.Frame(seconds);
        }
    }

    /// <summary>Destroys the entity and forgets it everywhere, as the game's frame ends.</summary>
    public void Destroy(Entity entity)
    {
        _manager.Entities.Destroy(entity);
        ReadOnlySpan<Entity> destroyed = _manager.Entities.Destroyed;
        Animation.RemoveDestroyed(destroyed);
        ReadOnlySpan<ComponentKind> kinds = _manager.Kinds.All;
        for (int index = 0; index < kinds.Length; index++)
        {
            kinds[index].RemoveDestroyed(destroyed);
        }

        _manager.Transforms.RemoveDestroyed(destroyed);
        _manager.Names.RemoveDestroyed(destroyed);
        _manager.Entities.Sweep();
    }

    /// <summary>Whether what plays into the character's FullBody now is the clip.</summary>
    public bool IsPlaying(Entity character, string path)
    {
        return Find(character).IsPlaying(AnimatorDescription.FullBody, path);
    }

    public AnimatedCharacter Find(Entity character)
    {
        return Animation.Animators.Find(character) ?? throw new InvalidOperationException("The character plays nothing.");
    }

    public void Dispose()
    {
        _manager.Dispose();
    }

    private string SetupJson()
    {
        StringBuilder json = new StringBuilder();
        json.Append("{ \"skeleton\": ").Append(Quote(AnimationManagerTestsBuilder.BodySkeleton)).Append(", \"scopes\": [\"FullBody\", \"UpperBody\"]");
        json.Append(", \"nodes\": [ { \"type\": \"scope\", \"id\": \"full\", \"scope\": \"FullBody\" }, { \"type\": \"scope\", \"id\": \"upper\", \"scope\": \"UpperBody\" }");
        json.Append(", { \"type\": \"blendByMask\", \"id\": \"layer\", \"mask\": \"UpperBody\" }");
        string last = "layer";
        if (_reaches)
        {
            json.Append(", { \"type\": \"limbIk\", \"id\": \"reach\", \"limb\": ").Append(Quote(Limb)).Append(" }");
            last = "reach";
        }

        json.Append(", { \"type\": \"output\", \"id\": \"output\" } ]");
        json.Append(", \"links\": [ { \"from\": \"full\", \"to\": \"layer\", \"input\": \"Base\" }, { \"from\": \"upper\", \"to\": \"layer\", \"input\": \"Layer\" }");
        if (_reaches)
        {
            json.Append(", { \"from\": \"layer\", \"to\": \"reach\", \"input\": \"Pose\" }");
        }

        json.Append(", { \"from\": ").Append(Quote(last)).Append(", \"to\": \"output\", \"input\": \"Pose\" } ]");
        if (_machine)
        {
            json.Append(", \"machines\": { \"Locomotion\": { \"scope\": \"FullBody\", \"entry\": \"Idle\", \"states\": { \"Idle\": { \"plays\": \"Idle.slclip\" } } } }");
        }

        json.Append(", \"timelines\": { ").Append(string.Join(", ", _timelines)).Append(" } }");
        return json.ToString();
    }

    private static string Times(float start, float length)
    {
        return ", \"start\": " + Number(start) + ", \"length\": " + Number(length);
    }

    /// <summary>The small test body's rig with its translations in units <paramref name="units"/> times smaller.</summary>
    private static Rig ScaledRig(float units)
    {
        Skeleton skeleton = new SkeletonTestsBuilder().WithBody().Build();
        RigTestsBuilder rig = new RigTestsBuilder();
        for (int joint = 0; joint < skeleton.JointCount; joint++)
        {
            int parent = skeleton.Parents[joint];
            string? parentName = null;
            if (parent >= 0)
            {
                parentName = skeleton.Names[parent];
            }

            JointTransform rest = skeleton.RestPose[joint];
            JointTransform scaled = new JointTransform(rest.Rotation, rest.Translation * units, rest.Scale);
            rig.WithJoint(skeleton.Names[joint], parentName, scaled);
        }

        return rig.WithRadius("hand_l", 0.1f * units).WithRadius("hand_r", 0.1f * units).Build();
    }
}
