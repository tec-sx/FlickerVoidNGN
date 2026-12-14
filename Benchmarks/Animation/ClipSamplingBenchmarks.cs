using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Poses;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// Decodes a compressed clip into a pose, as every playing clip does each frame: the humanoid's walk, which turns all 93 joints,
/// sampled at a time that moves on by a frame at 60 frames per second, so it reads each of the clip's segments in turn.
/// </summary>
[MemoryDiagnoser]
public class ClipSamplingBenchmarks
{
    private const float Step = 1 / 60f;

    private ClipBinding _walk = null!;
    private PoseBuffer _pose = null!;
    private float _time;

    [GlobalSetup]
    public void Setup()
    {
        HumanoidAssets assets = new();
        Clip walk = assets.GetClip(HumanoidAssets.Walk);
        _walk = new ClipBinding(walk, assets.Body);
        _pose = assets.Body.CreatePose();
    }

    [Benchmark]
    public void Sample()
    {
        _time = (_time + Step) % _walk.Clip.Duration;
        ClipSampler.Sample(_walk, _time, _pose);
    }
}
