using System.Numerics;

using Arch.Core;

using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Animation;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Benchmarks.Animation;

/// <summary>
/// Plays a crowd of humanoids through the animation system's frame on the game's workers, whole and phase by phase: each walks
/// or runs at a speed of its own through the humanoid setup, waving and breathing (<see cref="HumanoidAssets"/>). Gathering reads
/// the animators on the calling thread, evaluating and skinning run on the workers, and finishing moves the characters and
/// places what hangs on them.
/// </summary>
[MemoryDiagnoser]
public class AnimationSystemBenchmarks
{
    private const float Step = 1 / 60f;

    private string _folder = "";
    private Game _game = null!;
    private AnimationSystem _system = null!;

    [Params(20, 200, 2_000)]
    public int Characters { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        string name = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(_folder);
        _game = new Game(NullLoggerFactory.Instance);
        _system = _game.AddAnimation();
        HumanoidAssets assets = new();
        assets.Write(_folder, _game.Data);
        ContentManager content = new(_folder);
        _game.Services.AddService<IContentManager>(content);
        float side = MathF.Sqrt(Characters);
        int row = (int)MathF.Ceiling(side);
        for (int index = 0; index < Characters; index++)
        {
            Animator animator = new()
            {
                Setup = HumanoidAssets.Setup,
                Plays = { [Animator.FullBody] = HumanoidAssets.Move, [HumanoidAssets.UpperBody] = HumanoidAssets.Wave },
                MeasureMotion = false,
            };
            float speed = 1.5f + (index % 11 * 0.25f);
            AnimationParameters parameters = new() { Values = { ["Speed"] = speed } };
            Transform placed = new() { Position = new Vector3(index % row, 0, index / row) };
            MeshRenderer renderer = new() { Mesh = HumanoidAssets.Mesh };
            _game.World.Create(renderer, animator, parameters, placed);
        }

        _system.Play(Step);
        if (_system.Statistics.Characters != Characters)
        {
            throw new InvalidOperationException($"Only {_system.Statistics.Characters} of {Characters} characters play.");
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _game.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Benchmark(Baseline = true)]
    public void Frame()
    {
        _system.Play(Step);
    }

    [Benchmark]
    public void Gather()
    {
        _system.Gather(Step);
    }

    [Benchmark]
    public void Evaluate()
    {
        _system.Evaluate();
    }

    [Benchmark]
    public void Skin()
    {
        _system.Skin();
    }

    [Benchmark]
    public void Finish()
    {
        _system.Finish();
    }
}
