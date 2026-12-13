using System.Numerics;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Animation.Sockets;
using FlickerVoid.EngineLegacy.Animation.Tests.Clips;
using FlickerVoid.EngineLegacy.Animation.Tests.Skeletons;
using FlickerVoid.EngineLegacy.Gameplay.Facts;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Events;
using FlickerVoid.EngineLegacy.Runtime.Geometry;
using FlickerVoid.EngineLegacy.Runtime.Jobs;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Frames;

/// <summary>
/// Builds an animation system over a world of drawn meshes with animators and a temporary content folder of rigs, skeletons,
/// clips, blend spaces and setups, deleted when disposed. <see cref="Slider"/>'s rig has a root and a bone a metre above it,
/// whose takes slide the bone a metre along X over a second (Slide, looping; Slide Once, held at its end), keep it still (Stand)
/// or grow it to twice its size (Grow); the bone's skin reaches half a metre. <see cref="Body"/>'s rig is the small test body,
/// bound where it rests, its hands' skins reaching a tenth of a metre; <see cref="BodySkeleton"/> is the same body as a file,
/// with an UpperBody mask.
/// </summary>
internal sealed class AnimationSystemTestsBuilder : IDisposable
{
    public const string Slider = "Slider.glb";

    public const string Body = "Body.glb";

    public const string BodySkeleton = "Body.fvskeleton";

    private readonly World _world = World.Create();
    private readonly SkinPalette _palette = new();
    private readonly Game _game = new(NullLoggerFactory.Instance);
    private readonly List<AnimationEvent> _events = [];
    private readonly string _contentFolder;
    private readonly ContentManager _content;
    private Jobs? _jobs;
    private IGroundProbe? _ground;
    private ILogger _logger = NullLogger.Instance;

    public AnimationSystemTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
        _content = new ContentManager(_contentFolder);
        _game.AddAnimation();
        _game.Events.Handle<AnimationEvent>(HandleEvent);
        WithRig(Slider, SliderRig());
        WithRig(Body, BodyRig());
        WithSkeleton(BodySkeleton, BodySkeletonFile());
    }

    public World World => _world;

    public SkinPalette Palette => _palette;

    /// <summary>The game's data types, which saves are written with.</summary>
    public DataTypes Data => _game.Data;

    /// <summary>The game's facts, which setups' conditions read.</summary>
    public IFactDatabase Facts => _game.Facts;

    /// <summary>The game's events, which the system sends on.</summary>
    public EventBus Events => _game.Events;

    /// <summary>Writes the rig beside the model, as the content build would.</summary>
    public AnimationSystemTestsBuilder WithRig(string model, Rig rig)
    {
        string path = Rig.GetPath(model);
        using FileStream stream = CreateFile(path);
        RigFile.Write(rig, stream);
        return this;
    }

    public AnimationSystemTestsBuilder WithSkeleton(string path, SkeletonFile file)
    {
        using FileStream stream = CreateFile(path);
        JsonSerializer.Serialize(stream, file, AnimationJsonContext.Default.SkeletonFile);
        return this;
    }

    /// <summary>Writes the clip where the content build puts a built <c>.fvclip</c>, beside it with <c>.bin</c> added.</summary>
    public AnimationSystemTestsBuilder WithClip(string path, Clip clip)
    {
        using FileStream stream = CreateFile(path + ".bin");
        ClipBinary.Write(clip, stream);
        return this;
    }

    /// <summary>A clip of the small test body, shaped by <paramref name="shape"/>, written as <see cref="WithClip(string, Clip)"/> does.</summary>
    public AnimationSystemTestsBuilder WithClip(string path, Func<ClipCompressorTestsBuilder, ClipCompressorTestsBuilder> shape)
    {
        ClipCompressorTestsBuilder builder = new();
        Clip clip = shape(builder).Build();
        return WithClip(path, clip);
    }

    public AnimationSystemTestsBuilder WithBlendSpace(string path, BlendSpaceFile file)
    {
        using FileStream stream = CreateFile(path);
        JsonSerializer.Serialize(stream, file, AnimationJsonContext.Default.BlendSpaceFile);
        return this;
    }

    public AnimationSystemTestsBuilder WithCharacterFile(string path, CharacterFile file)
    {
        using FileStream stream = CreateFile(path);
        JsonSerializer.Serialize(stream, file, AnimationJsonContext.Default.CharacterFile);
        return this;
    }

    public AnimationSystemTestsBuilder WithMotions(string path, MotionMapFile file)
    {
        using FileStream stream = CreateFile(path);
        JsonSerializer.Serialize(stream, file, AnimationJsonContext.Default.MotionMapFile);
        return this;
    }

    /// <summary>Finds the ground for characters' feet through <paramref name="ground"/>, as physics would.</summary>
    public AnimationSystemTestsBuilder WithGround(IGroundProbe ground)
    {
        _ground = ground;
        return this;
    }

    public AnimationSystemTestsBuilder WithTargets(Entity entity, AnimationTargets targets)
    {
        _world.Add(entity, targets);
        return this;
    }

    /// <summary>Sends the impulse on the game's events and dispatches them, as game code would between frames.</summary>
    public void SendImpulse(AnimationImpulse impulse)
    {
        _game.Events.Send(in impulse);
        _game.Events.Dispatch();
    }

    public AnimationSystemTestsBuilder WithSetup(string path, PoseGraphFile file)
    {
        byte[] json = PoseGraphFile.Write(file, _game.Data);
        string fullPath = Path.Combine(_contentFolder, path);
        File.WriteAllBytes(fullPath, json);
        return this;
    }

    /// <summary>Reports the file changed on disk, as the content watcher would.</summary>
    public void NotifyChanged(string path)
    {
        _content.NotifyChanged(path);
    }

    /// <summary>Reports the model's rig changed on disk, as the content watcher would.</summary>
    public void NotifyRigChanged(string model)
    {
        string path = Rig.GetPath(model);
        _content.NotifyChanged(path);
    }

    public AnimationSystemTestsBuilder WithCharacter(string mesh, MeshAnimator animator, out Entity entity)
    {
        MeshRenderer renderer = new() { Mesh = mesh };
        entity = _world.Create(renderer, animator);
        return this;
    }

    /// <summary>A drawn character of the mesh playing the animator, named <paramref name="name"/>, where <paramref name="transform"/> puts it.</summary>
    public AnimationSystemTestsBuilder WithAnimator(string mesh, Animator animator, out Entity entity, Transform? transform = null, string name = "Hero")
    {
        MeshRenderer renderer = new() { Mesh = mesh };
        Transform placed = transform ?? new Transform();
        EntityName named = new(name);
        entity = _world.Create(renderer, animator, placed, named);
        return this;
    }

    public AnimationSystemTestsBuilder WithParameters(Entity entity, AnimationParameters parameters)
    {
        _world.Add(entity, parameters);
        return this;
    }

    /// <summary>An entity hanging on the socket, nested under the entity named <paramref name="parent"/> when there is one.</summary>
    public AnimationSystemTestsBuilder WithSocket(SocketAttachment socket, out Entity entity, string? parent = null)
    {
        Transform transform = new();
        entity = _world.Create(socket, transform);
        if (parent is not null)
        {
            _world.Add(entity, new EntityParent(parent));
        }

        return this;
    }

    public AnimationSystemTestsBuilder WithLogger(ILogger logger)
    {
        _logger = logger;
        return this;
    }

    /// <summary>Runs the system's jobs on worker threads of a pool of its own, in place of the calling thread.</summary>
    public AnimationSystemTestsBuilder WithWorkers(int workers)
    {
        _jobs = new Jobs(workers);
        return this;
    }

    public AnimationSystem Build()
    {
        return new AnimationSystem(_world, _palette, () => _content, () => _jobs ?? Jobs.Inline)
        {
            Types = _game.Data,
            Events = _game.Events,
            Ground = () => _ground,
            Facts = _game.Facts,
            Services = _game.Services,
            Logger = _logger,
        };
    }

    public float TimeOf(Entity entity) => _world.Get<MeshAnimator>(entity).Time;

    public Transform TransformOf(Entity entity) => _world.Get<Transform>(entity);

    /// <summary>The events the system sent since the last call, as the game's handlers get them.</summary>
    public IReadOnlyList<AnimationEvent> DispatchEvents()
    {
        _events.Clear();
        _game.Events.Dispatch();
        return [.. _events];
    }

    /// <summary>Where the entity's skin takes a point of its model in the bind pose, by the joint's dual quaternion and scale.</summary>
    public Vector3 Skin(Entity entity, int joint, Vector3 point)
    {
        _palette.TryGet(entity.Id, out SkinPose pose).Should().BeTrue("the entity is posed");
        Span<Vector4> joints = _palette.GetJoints(pose);
        Span<Vector4> scales = _palette.GetScales(pose);
        Vector4 real = joints[joint * 2];
        Vector4 dual = joints[(joint * 2) + 1];
        Quaternion rotation = new(real.X, real.Y, real.Z, real.W);
        Quaternion moved = new(dual.X, dual.Y, dual.Z, dual.W);
        DualQuaternion skin = new(rotation, moved);
        Vector3 scaled = point;
        if (!scales.IsEmpty)
        {
            Vector4 scale = scales[joint];
            scaled = point * new Vector3(scale.X, scale.Y, scale.Z);
        }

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

    public static GameTime Frame(float seconds)
    {
        TimeSpan elapsed = TimeSpan.FromSeconds(seconds);
        return new GameTime(elapsed, elapsed, 1);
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
        RigTestsBuilder rig = new();
        for (int joint = 0; joint < skeleton.JointCount; joint++)
        {
            int parent = skeleton.Parents[joint];
            string? parentName = parent < 0 ? null : skeleton.Names[parent];
            JointTransform rest = skeleton.RestPose[joint];
            if (skeleton.Names[joint] == "pelvis")
            {
                rest = rest with { Translation = new Vector3(0, pelvis, 0) };
            }

            rig.WithJoint(skeleton.Names[joint], parentName, rest);
        }

        foreach (string morph in morphs)
        {
            rig.WithMorph(morph);
        }

        return rig.WithRadius("hand_l", 0.1f).WithRadius("hand_r", 0.1f).Build();
    }

    /// <summary>The small test body as a skeleton file, its UpperBody mask the spine and all above it.</summary>
    public static SkeletonFile BodySkeletonFile()
    {
        Skeleton skeleton = new SkeletonTestsBuilder().WithBody().Build();
        SkeletonFile file = new() { Translated = ["root"] };
        for (int joint = 0; joint < skeleton.JointCount; joint++)
        {
            int parent = skeleton.Parents[joint];
            string? parentName = parent < 0 ? null : skeleton.Names[parent];
            JointTransform rest = skeleton.RestPose[joint];
            file.Joints.Add(new SkeletonFileJoint { Name = skeleton.Names[joint], Parent = parentName, Rotation = rest.Rotation, Translation = rest.Translation, Scale = rest.Scale });
        }

        SkeletonFileMask upperBody = new();
        upperBody.Branches.Add("spine", 1);
        file.Masks.Add("UpperBody", upperBody);
        return file;
    }

    /// <summary>A setup on the body's skeleton file: FullBody under UpperBody, which the mask lays over it.</summary>
    public static PoseGraphFile LayeredSetup()
    {
        PoseGraphFile file = new() { Skeleton = BodySkeleton, Scopes = ["FullBody", "UpperBody"] };
        file.Nodes.Add(new ScopeNode { Id = "full", Scope = "FullBody" });
        file.Nodes.Add(new ScopeNode { Id = "upper", Scope = "UpperBody" });
        file.Nodes.Add(new BlendByMaskNode { Id = "layer", Mask = "UpperBody" });
        file.Nodes.Add(new OutputNode { Id = "output" });
        file.Links.Add(new GraphLink { From = "full", To = "layer", Input = "Base" });
        file.Links.Add(new GraphLink { From = "upper", To = "layer", Input = "Layer" });
        file.Links.Add(new GraphLink { From = "layer", To = "output", Input = "Pose" });
        return file;
    }

    public void Dispose()
    {
        _jobs?.Dispose();
        _game.Dispose();
        World.Destroy(_world);
        Directory.Delete(_contentFolder, recursive: true);
    }

    private FileStream CreateFile(string path)
    {
        string fullPath = Path.Combine(_contentFolder, path);
        return File.Create(fullPath);
    }

    private void HandleEvent(in AnimationEvent passed)
    {
        _events.Add(passed);
    }
}
