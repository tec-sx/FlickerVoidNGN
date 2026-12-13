using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Playables;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// Updates and evaluates a humanoid's setup for a frame, as a character's play does on the workers: the walk and run blended by
/// speed in the full body's scope, a wave in the upper body's, laid over it by the upper body's mask, and a breath added to the
/// spine.
/// </summary>
[MemoryDiagnoser]
public class PoseGraphBenchmarks
{
    private const float Step = 1 / 60f;

    private PoseGraphInstance _instance = null!;

    [GlobalSetup]
    public void Setup()
    {
        HumanoidAssets assets = new();
        PoseGraph graph = PoseGraph.Compile(assets.SetupFile, assets.Body, assets);
        _instance = new PoseGraphInstance(graph);
        BlendSpaceBinding moving = new(assets.MoveSpace, assets.Body);
        Clip waveClip = assets.GetClip(HumanoidAssets.Wave);
        ClipBinding waving = new(waveClip, assets.Body);
        BlendSpacePlayable walkAndRun = new(moving);
        ClipPlayable wave = new(waving);
        _instance.Play(Animator.FullBody, walkAndRun);
        _instance.Play(HumanoidAssets.UpperBody, wave);
        _instance.SetParameter("Speed", 2.5f);
        _instance.Update(Step);
        _instance.Evaluate();
    }

    [Benchmark]
    public void UpdateAndEvaluate()
    {
        _instance.Update(Step);
        _instance.Evaluate();
    }
}
