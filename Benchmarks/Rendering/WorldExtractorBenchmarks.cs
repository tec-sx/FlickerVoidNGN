using System.Numerics;

using Arch.Core;

using BenchmarkDotNet.Attributes;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Benchmarks.Rendering;

/// <summary>Copies a world of meshes and point lights into a render scene, as every frame does before drawing.</summary>
[MemoryDiagnoser]
public class WorldExtractorBenchmarks
{
    private readonly WorldExtractor _extractor = new();
    private readonly RenderScene _scene = new();
    private World _world = null!;

    [Params(1_000, 10_000)]
    public int Entities { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _world = World.Create();
        _world.Create(new Camera(), new Transform());
        string[] materials = ["Paper.fvmat"];
        for (int index = 0; index < Entities; index++)
        {
            Transform transform = new() { Position = new Vector3(index % 100, 0, index / 100) };
            MeshRenderer renderer = new() { Mesh = "Room.glb", Materials = materials };
            if (index % 10 == 1)
            {
                _world.Create(transform, new PointLight());
            }
            else
            {
                _world.Create(renderer, transform);
            }
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        World.Destroy(_world);
    }

    [Benchmark]
    public void Extract()
    {
        _extractor.Extract(_world, _scene);
    }
}
