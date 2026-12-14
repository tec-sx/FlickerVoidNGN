using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// Blends two of the humanoid's poses, the walk's and the run's, half and half: over the whole body, as a blend space or a
/// cross-fade does, and over the upper body's mask, as a layer does.
/// </summary>
[MemoryDiagnoser]
public class PoseBlendBenchmarks
{
    private PoseBuffer _walk = null!;
    private PoseBuffer _run = null!;
    private PoseBuffer _output = null!;
    private float[] _upperBody = [];

    [GlobalSetup]
    public void Setup()
    {
        HumanoidAssets assets = new();
        Body body = assets.Body;
        _walk = body.CreatePose();
        _run = body.CreatePose();
        _output = body.CreatePose();
        Clip walk = assets.GetClip(HumanoidAssets.Walk);
        Clip run = assets.GetClip(HumanoidAssets.Run);
        ClipBinding walking = new(walk, body);
        ClipBinding running = new(run, body);
        ClipSampler.Sample(walking, 0.3f, _walk);
        ClipSampler.Sample(running, 0.2f, _run);
        JointMask upperBody = assets.Skeleton.FindMask(HumanoidAssets.UpperBody)!;
        _upperBody = upperBody.Weights.ToArray();
    }

    [Benchmark(Baseline = true)]
    public void Blend()
    {
        PoseMath.Blend(_walk, _run, 0.5f, _output);
    }

    [Benchmark]
    public void BlendMasked()
    {
        PoseMath.BlendMasked(_walk, _run, 0.5f, _upperBody, _output);
    }
}
