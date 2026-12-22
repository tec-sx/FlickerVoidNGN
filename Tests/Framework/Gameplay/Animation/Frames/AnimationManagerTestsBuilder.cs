using System;
using System.IO;
using System.Numerics;
using System.Text;
using Straylight.Engine.Managers.Threads;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Gameplay.Navigation;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using SkeletonBody = Straylight.Framework.Gameplay.Animation.Skeletons.Body;

namespace Straylight.Framework.Gameplay.Animation.Tests.Frames;

/// <summary>
/// An Animation Manager over entities, a physics world and files of its own in memory, stepped frame by frame as a game steps it.
/// <see cref="Slider"/>'s rig has a root and a bone a metre above it, whose takes slide the bone a metre along X over a second
/// (Slide, looping; Slide Once, held at its end), keep it still (Stand) or grow it to twice its size (Grow); the bone's skin
/// reaches half a metre. <see cref="Body"/>'s rig is the small test body, bound where it rests, its hands' skins reaching a tenth
/// of a metre; <see cref="BodySkeleton"/> is the same body as a file, with an UpperBody mask.
/// </summary>
public sealed class AnimationManagerTestsBuilder : IDisposable
{
    public const string Slider = "Slider.glb";

    public const string Body = "Body.glb";

    public const string BodySkeleton = "Body.slskeleton";

    private const string AnimatorKindName = "animator";

    private readonly MemoryManager _memory;
    private ThreadManager? _threads;
    private PhysicsManager? _physics;
    private NavigationManager? _navigation;
    private AnimationManager? _animation;
    private int _workers;

    public AnimationManagerTestsBuilder()
    {
        Tags = new TagRegistry();
        EntityTags = new TagTable(Tags, new RuleChanges());
        Facts = new FactDatabase(Tags, new RuleChanges());
        Rules = new RuleTypes(Tags);
        Entities = new EntityManager();
        Transforms = new TransformManager();
        Names = new EntityNames(Entities);
        Kinds = new ComponentKinds();
        Tasks = new BehaviourTaskTypes();
        LogOptions logOptions = new LogOptions();
        logOptions.Outputs = new ILogOutput[] { Output };
        Log = new Log(logOptions);
        MemoryOptions memoryOptions = new MemoryOptions();
        memoryOptions.FrameArenaBytes = 4096;
        _memory = new MemoryManager(memoryOptions, Log.Category("Memory"));
        ResourceOptions resourceOptions = new ResourceOptions();
        resourceOptions.Sources = new IFileSource[] { Files };
        Resources = new ResourceManager(resourceOptions, Log.Category("Resources"), _memory);
        WithRig(Slider, SliderRig());
        WithRig(Body, BodyRig());
        WithFile(BodySkeleton, BodySkeletonJson());
    }

    public TagRegistry Tags { get; }

    public TagTable EntityTags { get; }

    public FactDatabase Facts { get; }

    public RuleTypes Rules { get; }

    public EntityManager Entities { get; }

    public TransformManager Transforms { get; }

    public EntityNames Names { get; }

    public ComponentKinds Kinds { get; }

    public BehaviourTaskTypes Tasks { get; }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    public Log Log { get; }

    public ResourceManager Resources { get; }

    public PhysicsManager Physics
    {
        get
        {
            return _physics ?? throw new InvalidOperationException("Build first.");
        }
    }

    public NavigationManager Navigation
    {
        get
        {
            return _navigation ?? throw new InvalidOperationException("Build first.");
        }
    }

    public AnimationManager Animation
    {
        get
        {
            return _animation ?? throw new InvalidOperationException("Build first.");
        }
    }

    /// <summary>Writes the rig beside the model, as the content build would.</summary>
    public AnimationManagerTestsBuilder WithRig(string model, Rig rig)
    {
        using MemoryStream stream = new MemoryStream();
        RigFile.Write(rig, stream);
        Files.Add(Rig.GetPath(model), stream.ToArray());
        return this;
    }

    /// <summary>Writes the clip where the content build puts a built <c>.slclip</c>, beside it with <c>.bin</c> added.</summary>
    public AnimationManagerTestsBuilder WithClip(string path, Clip clip)
    {
        using MemoryStream stream = new MemoryStream();
        ClipBinary.Write(clip, stream);
        Files.Add(path + AnimationLibrary.BuiltClipSuffix, stream.ToArray());
        return this;
    }

    /// <summary>A clip of the small test body, shaped by <paramref name="shape"/>, written as <see cref="WithClip(string, Clip)"/> does.</summary>
    public AnimationManagerTestsBuilder WithClip(string path, Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape)
    {
        ClipCompressorTestsBuilder builder = new ClipCompressorTestsBuilder();
        Clip clip = shape(builder).Build();
        return WithClip(path, clip);
    }

    /// <summary>A text file: a setup, a skeleton, a blend space, an actor file or a motion map.</summary>
    public AnimationManagerTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    /// <summary>Runs the manager's poses on worker threads of a pool of its own, in place of the calling thread.</summary>
    public AnimationManagerTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    /// <summary>Tells of the file as changed on disk, as the content watcher would; the next frame reads it again.</summary>
    public void NotifyChanged(string path)
    {
        Resources.NotifyChanged(path);
    }

    public AnimationManager Build()
    {
        _threads = new ThreadManager(_workers, Log.Category("Threads"));
        _physics = new PhysicsManager(Transforms, Names, Kinds, new VolumeShapes(), Tags, EntityTags, _threads, Log.Category("Physics"));
        _navigation = new NavigationManager(Transforms, Kinds, Tasks, Tags, _physics, _threads, new NavigationOptions(), Log.Category("Navigation"));
        _animation = new AnimationManager(Entities, Transforms, Names, Kinds, Tasks, Tags, EntityTags, Facts, Rules, _navigation, Resources, _threads, Log.Category("Animation"));
        return _animation;
    }

    /// <summary>An entity with a place, named by an id so saves and timelines find it.</summary>
    public Entity Place(Transform place, ulong id = 0)
    {
        Entity entity = Entities.Create();
        Transforms.Add(entity, place, Entity.None);
        if (id != 0)
        {
            Names.Set(entity, new EntityId(id), null);
        }

        return entity;
    }

    public Entity Place(Vector3 position)
    {
        Transform place = Transform.Identity;
        place.Position = position;
        return Place(place);
    }

    /// <summary>An actor playing the animator, where <paramref name="place"/> puts it (at the origin when none).</summary>
    public Entity Actor(AnimatorDescription description, Transform? place = null, ulong id = 0)
    {
        Transform placed = Transform.Identity;
        if (place.HasValue)
        {
            placed = place.Value;
        }

        Entity entity = Place(placed, id);
        Animation.Animators.Add(entity, description);
        return entity;
    }

    /// <summary>One frame as a game runs it: changed files told, the animation updated, then what moved published.</summary>
    public void Frame(float seconds)
    {
        Resources.DeliverChanges();
        Animation.Update(seconds);
        Transforms.UpdateWorld();
    }

    /// <summary>A frame of the game's seconds and real ones, as a paused game runs it with a stage open.</summary>
    public void Frame(float seconds, float unscaled)
    {
        Resources.DeliverChanges();
        Animation.Update(seconds, unscaled);
        Transforms.UpdateWorld();
    }

    /// <summary>What the animator kind writes of every animator into a save, as the game's save writes it.</summary>
    public byte[] Save()
    {
        SaveWriter writer = new SaveWriter(Tags);
        ComponentKind kind = Kinds.Find(AnimatorKindName)!;
        kind.Save(Animation.Animators.Entities, Names, writer);
        return writer.Written.ToArray();
    }

    /// <summary>Lays a save <see cref="Save"/> wrote back onto the animators, as the game's load does.</summary>
    public void Load(byte[] save)
    {
        SaveReader reader = new SaveReader(save, Tags);
        ComponentKind kind = Kinds.Find(AnimatorKindName)!;
        kind.Load(Animation.Animators.Entities, Names, ref reader);
    }

    /// <summary>Where the entity's skin takes a point of its model in the bind pose, by the joint's dual quaternion and scale.</summary>
    public Vector3 Skin(Entity entity, int joint, Vector3 point)
    {
        ReadOnlySpan<Vector4> joints = Animation.Animators.GetPose(entity);
        joints.Length.Should().BeGreaterThan(0, "the entity is posed");
        ReadOnlySpan<Vector4> scales = Animation.Animators.GetScales(entity);
        Vector4 real = joints[joint * 2];
        Vector4 dual = joints[(joint * 2) + 1];
        Quaternion rotation = new Quaternion(real.X, real.Y, real.Z, real.W);
        Quaternion moved = new Quaternion(dual.X, dual.Y, dual.Z, dual.W);
        DualQuaternion skin = new DualQuaternion(rotation, moved);
        Vector4 scale = scales[joint];
        Vector3 scaled = point * new Vector3(scale.X, scale.Y, scale.Z);
        return skin.Transform(scaled);
    }

    /// <summary>Where the skin of the small test body's joint takes the joint itself, its place in the posed model.</summary>
    public Vector3 SkinJoint(Entity entity, string joint)
    {
        Skeleton skeleton = new SkeletonTestsBuilder().WithBody().Build();
        int index = skeleton.Find(joint);
        Vector3 bound = skeleton.ModelRestPose[index].Translation;
        return Skin(entity, index, bound);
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

    /// <summary>An animator of the model playing <paramref name="path"/> in its whole body.</summary>
    public static AnimatorDescription Plays(string model, string path)
    {
        AnimatorDescription description = new AnimatorDescription();
        description.Model = model;
        description.Plays[AnimatorDescription.FullBody] = path;
        return description;
    }

    public static Transform At(Vector3 position, Quaternion rotation, float scale = 1)
    {
        Transform place = Transform.Identity;
        place.Position = position;
        place.Rotation = rotation;
        place.Scale = new Vector3(scale);
        return place;
    }

    public static Rig SliderRig()
    {
        return new RigTestsBuilder()
            .WithJoint("root", null, Vector3.Zero)
            .WithJoint("bone", "root", new Vector3(0, 1, 0))
            .WithTake("Slide", "bone", Vector3.UnitX)
            .WithTake("Slide Once", "bone", Vector3.UnitX, loop: false)
            .WithTake("Grow", "bone", Vector3.Zero, scale: 2)
            .WithTake("Stand", "bone", Vector3.Zero)
            .WithRadius("bone", 0.5f)
            .Build();
    }

    /// <summary>
    /// The small test body as a model's rig, bound where it rests, with <paramref name="pelvis"/> for its pelvis's height, skinning
    /// a mesh with the morphs named.
    /// </summary>
    public static Rig BodyRig(float pelvis = 1, params string[] morphs)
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
            if (skeleton.Names[joint] == "pelvis")
            {
                rest = new JointTransform(rest.Rotation, new Vector3(0, pelvis, 0), rest.Scale);
            }

            rig.WithJoint(skeleton.Names[joint], parentName, rest);
        }

        foreach (string morph in morphs)
        {
            rig.WithMorph(morph);
        }

        return rig.WithRadius("hand_l", 0.1f).WithRadius("hand_r", 0.1f).Build();
    }

    /// <summary>
    /// The small test body as a skeleton file, its UpperBody mask the spine and all above it, its translations in units
    /// <paramref name="units"/> times smaller.
    /// </summary>
    public static string BodySkeletonJson(float units = 1)
    {
        Skeleton skeleton = new SkeletonTestsBuilder().WithBody().Build();
        StringBuilder json = new StringBuilder();
        json.Append("{ \"translated\": [\"root\"], \"masks\": { \"UpperBody\": { \"branches\": { \"spine\": 1 } } }, \"joints\": [");
        for (int joint = 0; joint < skeleton.JointCount; joint++)
        {
            if (joint > 0)
            {
                json.Append(", ");
            }

            JointTransform rest = skeleton.RestPose[joint];
            Vector3 translation = rest.Translation * units;
            json.Append("{ \"name\": \"").Append(skeleton.Names[joint]).Append('"');
            int parent = skeleton.Parents[joint];
            if (parent >= 0)
            {
                json.Append(", \"parent\": \"").Append(skeleton.Names[parent]).Append('"');
            }

            json.Append(", \"translation\": [").Append(Number(translation.X)).Append(", ").Append(Number(translation.Y)).Append(", ").Append(Number(translation.Z)).Append(']');
            json.Append(", \"rotation\": [").Append(Number(rest.Rotation.X)).Append(", ").Append(Number(rest.Rotation.Y)).Append(", ").Append(Number(rest.Rotation.Z)).Append(", ").Append(Number(rest.Rotation.W)).Append("] }");
        }

        json.Append("] }");
        return json.ToString();
    }

    /// <summary>A setup on the body's skeleton file (or <paramref name="skeleton"/>): FullBody under UpperBody, which the mask lays over it.</summary>
    public static string LayeredSetupJson(string skeleton = BodySkeleton, string extra = "")
    {
        string json = """
            {
              "skeleton": "SKELETON",
              "scopes": ["FullBody", "UpperBody"],
              "nodes": [
                { "type": "scope", "id": "full", "scope": "FullBody" },
                { "type": "scope", "id": "upper", "scope": "UpperBody" },
                { "type": "blendByMask", "id": "layer", "mask": "UpperBody" },
                { "type": "output", "id": "output" }
              ],
              "links": [
                { "from": "full", "to": "layer", "input": "Base" },
                { "from": "upper", "to": "layer", "input": "Layer" },
                { "from": "layer", "to": "output", "input": "Pose" }
              ]EXTRA
            }
            """;
        string named = json.Replace("SKELETON", skeleton, StringComparison.Ordinal);
        return named.Replace("EXTRA", extra, StringComparison.Ordinal);
    }

    /// <summary>The joint's place in the model when the clip the shape makes plays on the small test body at the time.</summary>
    public static JointTransform PlaceIn(Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape, float time, string joint)
    {
        ClipCompressorTestsBuilder builder = new ClipCompressorTestsBuilder();
        Clip clip = shape(builder).Build();
        SkeletonBody body = builder.CreateBody();
        ClipBinding binding = new ClipBinding(clip, body);
        JointTransform[] model = ClipCompressorTestsBuilder.SampleModel(binding, time);
        int index = body.Skeleton.Find(joint);
        return model[index];
    }

    public void Dispose()
    {
        if (_animation is not null)
        {
            _animation.Dispose();
        }

        if (_physics is not null)
        {
            _physics.Dispose();
        }

        if (_threads is not null)
        {
            _threads.Dispose();
        }

        Resources.Dispose();
        _memory.Dispose();
    }

    /// <summary>The number as JSON writes it.</summary>
    public static string Number(float value)
    {
        return value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    }
}
