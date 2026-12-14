using System.Numerics;

using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// Turns a humanoid's pose into what its skin is drawn from, as each character does on the workers once its pose changed: from
/// each joint's place under its parent to its place in the model, then to the dual quaternion that takes the mesh's bound
/// vertices there.
/// </summary>
[MemoryDiagnoser]
public class SkinningBenchmarks
{
    private PoseBuffer _pose = null!;
    private RigBinding _binding = null!;
    private int[] _parents = [];
    private JointTransform[] _model = [];
    private JointTransform[] _skins = [];
    private Vector4[] _joints = [];

    [GlobalSetup]
    public void Setup()
    {
        HumanoidAssets assets = new();
        _pose = assets.Body.CreatePose();
        Clip walk = assets.GetClip(HumanoidAssets.Walk);
        ClipBinding walking = new(walk, assets.Body);
        ClipSampler.Sample(walking, 0.3f, _pose);
        _binding = new RigBinding(assets.Rig, assets.Skeleton);
        _parents = assets.Skeleton.Parents.ToArray();
        int joints = assets.Skeleton.JointCount;
        _model = new JointTransform[joints];
        _skins = new JointTransform[assets.Rig.JointCount];
        _joints = new Vector4[assets.Rig.JointCount * 2];
    }

    [Benchmark(Baseline = true)]
    public void LocalToModel()
    {
        PoseMath.ToModel(_pose, _parents, _model);
    }

    [Benchmark]
    public void LocalToModelToSkin()
    {
        PoseMath.ToModel(_pose, _parents, _model);
        _binding.ToSkin(_model, _skins, _joints, default);
    }
}
