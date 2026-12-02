using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Frames;
using FlickerVoid.Engine.Animation.Skeletons;
using FlickerVoid.Engine.Animation.Tests.Skeletons;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Content;
using FlickerVoid.Engine.Runtime.Jobs;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Animation.Tests.Frames;

/// <summary>
/// Builds an animation system over a world of drawn meshes with animators and a temporary content folder of rigs, deleted when
/// disposed. <see cref="Slider"/>'s rig has a root and a bone a metre above it, whose takes slide the bone a metre along X over
/// a second (Slide, looping; Slide Once, held at its end) or grow it to twice its size (Grow).
/// </summary>
internal sealed class AnimationSystemTestsBuilder : IDisposable
{
    public const string Slider = "Slider.glb";

    private readonly World _world = World.Create();
    private readonly SkinPalette _palette = new();
    private readonly string _contentFolder;
    private readonly ContentManager _content;
    private Jobs? _jobs;

    public AnimationSystemTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _contentFolder = Path.Combine(Path.GetTempPath(), folderName);
        Directory.CreateDirectory(_contentFolder);
        _content = new ContentManager(_contentFolder);
        WithRig(Slider, SliderRig());
    }

    public World World => _world;

    public SkinPalette Palette => _palette;

    /// <summary>Writes the rig beside the model, as the content build would.</summary>
    public AnimationSystemTestsBuilder WithRig(string model, Rig rig)
    {
        string path = Rig.GetPath(model);
        string fullPath = Path.Combine(_contentFolder, path);
        using FileStream stream = File.Create(fullPath);
        RigFile.Write(rig, stream);
        return this;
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

    /// <summary>Runs the system's jobs on worker threads of a pool of its own, in place of the calling thread.</summary>
    public AnimationSystemTestsBuilder WithWorkers(int workers)
    {
        _jobs = new Jobs(workers);
        return this;
    }

    public AnimationSystem Build()
    {
        return new AnimationSystem(_world, _palette, () => _content, () => _jobs ?? Jobs.Inline);
    }

    public float TimeOf(Entity entity) => _world.Get<MeshAnimator>(entity).Time;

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
            .Build();
    }

    public void Dispose()
    {
        _jobs?.Dispose();
        World.Destroy(_world);
        Directory.Delete(_contentFolder, recursive: true);
    }
}
