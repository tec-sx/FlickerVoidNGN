using System.ComponentModel.Design;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Tests.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Tests.Frames;
using FlickerVoid.EngineLegacy.Animation.Scripting;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Timelines;

/// <summary>
/// Builds an animation system playing two characters of the test body on <see cref="AnimationSystemTestsBuilder.LayeredSetup"/>
/// with the timelines added: the Hero at the origin and the Innkeeper two metres along Z, beside a Door entity a metre along X with
/// a Handle nested under it, and a Key. The Hero's animator plays Idle in FullBody unless a machine is added. Its clips: Idle loops
/// for a second; Reach (half a second), Open (a second) and Swing (a second) play once. With a reach, the Hero reaches with its
/// left arm from its spine (1.3 m up) to its left hand, a limb 0.78 m long, by a limbIk node after the layers.
/// </summary>
internal sealed class TimelineTestsBuilder : IDisposable
{
    public const string Setup = "Timelines.fvanim";

    public const string Name = "Use.Door";

    public const string Limb = "Arm.Left";

    private const string Character = "Hero.fvcharacter";

    private const string ScaledBody = "Scaled.glb";

    private const string ScaledSkeleton = "Scaled.fvskeleton";

    private readonly AnimationSystemTestsBuilder _system = new();
    private readonly PoseGraphFile _setup = AnimationSystemTestsBuilder.LayeredSetup();
    private readonly List<TimelineEndedEvent> _ended = [];
    private readonly List<TimelineUsedEvent> _used = [];
    private readonly List<AnimationSound> _sounds = [];
    private readonly List<AnimationEvent> _events = [];
    private Animator _animator = new() { Setup = Setup, Skeleton = AnimationSystemTestsBuilder.BodySkeleton };
    private string _mesh = AnimationSystemTestsBuilder.Body;
    private float _scale = 1;
    private bool _reaches;
    private AnimationSystem? _built;
    private Entity _hero;
    private Entity _innkeeper;

    public TimelineTestsBuilder()
    {
        _system.Data.AddResolver(TimelineTestsJsonContext.Default);
        _system.Data.RegisterDerived<Effect, CountEffect>("count");
        _system.WithClip("Idle.fvclip", static clip => clip.WithFrames(31).WithHeld("spine", Vector3.UnitX, 0.1f));
        _system.WithClip("Reach.fvclip", static clip => clip.WithFrames(16).WithHeld("arm_l", Vector3.UnitZ, 0.5f).WithOptions(Once));
        _system.WithClip("Open.fvclip", static clip => clip.WithFrames(31).WithSwing("arm_l", Vector3.UnitY, 0.5f, 1).WithOptions(Once));
        _system.WithClip("Swing.fvclip", static clip => clip.WithFrames(31).WithSwing("spine", Vector3.UnitY, 0.5f, 1).WithOptions(Once));
        _animator.Plays["FullBody"] = "Idle.fvclip";
        _system.Events.Handle((in TimelineEndedEvent ended) => _ended.Add(ended));
        _system.Events.Handle((in TimelineUsedEvent used) => _used.Add(used));
        _system.WithLogger(Logger);
        _system.Events.Handle((in AnimationSound sound) => _sounds.Add(sound));
        _system.Events.Handle((in AnimationEvent passed) => _events.Add(passed));
        Door = _system.World.Create(new Transform { Position = new Vector3(1, 0, 0) }, new EntityName("Door"));
        Handle = _system.World.Create(new Transform { Position = new Vector3(1, 1, 0.5f) }, new EntityName("Handle"), new EntityParent("Door"));
        Key = _system.World.Create(new Transform { Position = new Vector3(5, 0, 5) }, new EntityName("Key"));
    }

    public World World => _system.World;

    public IFactDatabase Facts => _system.Facts;

    public Entity Hero => _hero;

    public Entity Innkeeper => _innkeeper;

    public Entity Door { get; }

    public Entity Handle { get; }

    public Entity Key { get; }

    public AnimationSystem System => _built ?? throw new InvalidOperationException("Build first.");

    public PoseGraphInstance HeroInstance => System.FindInstance(_hero) ?? throw new InvalidOperationException("The hero plays nothing.");

    public PoseGraphInstance InnkeeperInstance => System.FindInstance(_innkeeper) ?? throw new InvalidOperationException("The innkeeper plays nothing.");

    public IReadOnlyList<TimelineEndedEvent> Ended => _ended;

    public IReadOnlyList<TimelineUsedEvent> Used => _used;

    public ILogger Logger { get; } = Substitute.For<ILogger>();

    public IReadOnlyList<AnimationSound> Sounds => _sounds;

    public IReadOnlyList<AnimationEvent> Events => _events;

    /// <summary>The rules' context with the Hero acting on the Door and the system as a service.</summary>
    public ConditionContext Context
    {
        get
        {
            ServiceContainer services = new();
            services.AddService(typeof(AnimationSystem), System);
            return new ConditionContext(Facts) { Instigator = new WorldEntityView(World, _hero), Target = new WorldEntityView(World, Door), Services = services };
        }
    }

    private static ClipOptions Once => new() { RootMotion = RootMotionMode.None, Loop = false };

    /// <summary>A timeline with the Hero as its player and the Door as its target, the lanes added.</summary>
    public static TimelineFile Timeline(params TimelineLane[] lanes)
    {
        TimelineFile timeline = new()
        {
            Bindings =
            {
                new TimelineBinding { Name = "Actor", Source = TimelineBindingSource.Player },
                new TimelineBinding { Name = "Door", Source = TimelineBindingSource.Target },
                new TimelineBinding { Name = "Innkeeper", Source = TimelineBindingSource.Named },
                new TimelineBinding { Name = "Key", Source = TimelineBindingSource.Named },
            },
        };

        timeline.Lanes.AddRange(lanes);
        return timeline;
    }

    public static TimelineLane PlayLane(string binding, params PlayClip[] clips)
    {
        TimelineLane lane = new() { Binding = binding, Kind = TimelineLaneKind.Play, Scope = "FullBody" };
        lane.Clips.AddRange(clips);
        return lane;
    }

    public static PlayClip Plays(string path, float start, float length, float blend = 0) =>
        new() { Plays = path, Start = start, Length = length, BlendIn = blend, BlendOut = blend };

    public static TimelineLane EventLane(string binding, params TimelineEvent[] events)
    {
        TimelineLane lane = new() { Binding = binding, Kind = TimelineLaneKind.Events };
        lane.Events.AddRange(events);
        return lane;
    }

    public static TimelineLane Lane(string binding, TimelineLaneKind kind, params TimelineClip[] clips)
    {
        TimelineLane lane = new() { Binding = binding, Kind = kind };
        lane.Clips.AddRange(clips);
        return lane;
    }

    public TimelineTestsBuilder WithTimeline(string name, TimelineFile timeline)
    {
        _setup.Timelines[name] = timeline;
        return this;
    }

    /// <summary>The Hero reaches with its left arm (<see cref="Limb"/>), from its spine to its left hand, by a limbIk node after the layers.</summary>
    public TimelineTestsBuilder WithReach()
    {
        _reaches = true;
        _setup.Links.RemoveAll(static link => link.To == "output");
        _setup.Nodes.Add(new LimbIkNode { Id = "reach", Limb = Limb });
        _setup.Links.Add(new GraphLink { From = "layer", To = "reach", Input = "Pose" });
        _setup.Links.Add(new GraphLink { From = "reach", To = "output", Input = "Pose" });
        return this;
    }

    /// <summary>
    /// The Hero drawn at <paramref name="scale"/>, its body's skeleton in units that many times smaller so it stands as tall, at
    /// rest (no clip plays on it).
    /// </summary>
    public TimelineTestsBuilder WithScale(float scale)
    {
        _scale = scale;
        _mesh = ScaledBody;
        float units = 1 / scale;
        _system.WithRig(ScaledBody, ScaledRig(units));
        _system.WithSkeleton(ScaledSkeleton, ScaledSkeletonFile(units));
        _animator.Skeleton = ScaledSkeleton;
        _animator.Plays.Clear();
        return this;
    }

    /// <summary>Has the Door used at <paramref name="use"/>.</summary>
    public TimelineTestsBuilder WithUsePoint(UsePoint use)
    {
        World.Add(Door, use);
        return this;
    }

    /// <summary>Stands the Hero at <paramref name="position"/>, turned by <paramref name="rotation"/>.</summary>
    public void Place(Vector3 position, Quaternion rotation)
    {
        ref Transform transform = ref World.Get<Transform>(_hero);
        transform.Position = position;
        transform.Rotation = rotation;
    }

    /// <summary>A machine of one state playing Idle into FullBody, in place of the animator.</summary>
    public TimelineTestsBuilder WithMachine()
    {
        SetupMachine machine = new() { Scope = "FullBody", Entry = "Idle" };
        machine.States["Idle"] = new SetupState { Plays = "Idle.fvclip" };
        _setup.Machines["Locomotion"] = machine;
        _animator.Plays.Clear();
        return this;
    }

    public TimelineTestsBuilder Build()
    {
        if (_reaches)
        {
            CharacterFile file = new() { Skeleton = _animator.Skeleton, Ik = new CharacterIk { Limbs = { [Limb] = new CharacterLimb { Root = "spine", End = "hand_l" } } } };
            _system.WithCharacterFile(Character, file);
            _animator.Character = Character;
        }

        _system.WithSetup(Setup, _setup);
        Transform hero = new() { Scale = new Vector3(_scale) };
        _system.WithAnimator(_mesh, _animator, out _hero, hero, "Hero");
        Animator innkeeper = new() { Setup = Setup, Skeleton = AnimationSystemTestsBuilder.BodySkeleton };
        innkeeper.Plays["FullBody"] = "Idle.fvclip";
        Transform placed = new() { Position = new Vector3(0, 0, 2) };
        _system.WithAnimator(AnimationSystemTestsBuilder.Body, innkeeper, out _innkeeper, placed, "Innkeeper");
        _built = _system.Build();
        TransformHierarchy hierarchy = new();
        hierarchy.Update(World);
        Play(1 / 30f);
        return this;
    }

    /// <summary>Plays the timeline on the Hero toward the Door from the next frame.</summary>
    public void Start(string name = Name) => System.PlayTimeline(_hero, name, Door);

    public void Apply(Effect effect)
    {
        EffectList effects = new() { Effects = [effect] };
        effects.Apply(Context);
    }

    /// <summary>Starts a run of the nodes, each wired from the one before, after a start node; the run is finished when it ends.</summary>
    public FlowRun Run(params FlowNode[] nodes)
    {
        FlowGraph graph = CreateGraph(nodes);
        FlowRun run = new(graph, Context);
        run.Start();
        return run;
    }

    /// <summary>Resumes a run of the nodes wired as <see cref="Run"/> wires them at the node <paramref name="active"/>, as a load does.</summary>
    public FlowRun Resume(string active, params FlowNode[] nodes)
    {
        FlowGraph graph = CreateGraph(nodes);
        FlowRun run = new(graph, Context);
        run.Resume([active]);
        return run;
    }

    public Entity WithShot(string name, params ShotTimelinePlay[] plays)
    {
        ShotTimelines timelines = new() { Plays = [.. plays] };
        return World.Create(new EntityName(name), timelines);
    }

    /// <summary>Sends the event on the game's events and hands it out at once, as the director's are.</summary>
    public void Send<T>(in T sent)
        where T : struct
    {
        _system.Events.Send(in sent);
        _system.Events.Dispatch();
    }

    public void Play(float seconds, int frames = 1)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            System.Play(seconds);
            _system.Events.Dispatch();
        }
    }

    /// <summary>Whether what plays into the character's FullBody now is the clip.</summary>
    public bool IsPlaying(Entity character, string path)
    {
        PoseGraphInstance instance = System.FindInstance(character)!;
        Playables.Playable? playing = instance.GetPlaying("FullBody");
        Playables.Playable? wanted = System.FindSetup(character)?.FindPlayable(path)?.Playable;
        return playing is not null && ReferenceEquals(playing, wanted);
    }

    /// <summary>The saved animation written to JSON with the game's types and read back, as a save does.</summary>
    public SavedAnimation ThroughSave(SavedAnimation saved)
    {
        JsonTypeInfo info = _system.Data.Options.GetTypeInfo(typeof(SavedAnimation));
        string json = JsonSerializer.Serialize(saved, info);
        return (SavedAnimation)JsonSerializer.Deserialize(json, info)!;
    }

    public void Dispose()
    {
        _built?.Dispose();
        _system.Dispose();
    }

    /// <summary>The small test body's rig with its translations in units <paramref name="units"/> times smaller.</summary>
    private static Rig ScaledRig(float units)
    {
        Skeleton skeleton = new SkeletonTestsBuilder().WithBody().Build();
        RigTestsBuilder rig = new();
        for (int joint = 0; joint < skeleton.JointCount; joint++)
        {
            int parent = skeleton.Parents[joint];
            string? parentName = parent < 0 ? null : skeleton.Names[parent];
            JointTransform rest = skeleton.RestPose[joint];
            rig.WithJoint(skeleton.Names[joint], parentName, rest with { Translation = rest.Translation * units });
        }

        return rig.WithRadius("hand_l", 0.1f * units).WithRadius("hand_r", 0.1f * units).Build();
    }

    private static SkeletonFile ScaledSkeletonFile(float units)
    {
        SkeletonFile file = AnimationSystemTestsBuilder.BodySkeletonFile();
        foreach (SkeletonFileJoint joint in file.Joints)
        {
            joint.Translation *= units;
        }

        return file;
    }

    /// <summary>The nodes, named node0, node1 and so on, each wired from the one before, between a start and a finish node.</summary>
    private static FlowGraph CreateGraph(FlowNode[] nodes)
    {
        FlowGraph graph = new();
        Flow.Nodes.StartNode start = new() { Id = "start" };
        graph.Nodes.Add(start);
        string previous = start.Id;
        for (int index = 0; index < nodes.Length; index++)
        {
            FlowNode node = nodes[index];
            node.Id = $"node{index}";
            graph.Nodes.Add(node);
            graph.Links.Add(new FlowLink { From = previous, To = node.Id });
            previous = node.Id;
        }

        Flow.Nodes.FinishNode finish = new() { Id = "finish" };
        graph.Nodes.Add(finish);
        graph.Links.Add(new FlowLink { From = previous, To = finish.Id });
        return graph;
    }
}
