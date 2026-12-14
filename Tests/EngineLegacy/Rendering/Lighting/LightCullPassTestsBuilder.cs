using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Rendering.Lighting;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Lighting;

/// <summary>
/// Renders scenes of point lights on a <see cref="SceneRendererTestsBuilder"/> and reads back the clusters the GPU sorted them into,
/// beside the clusters the CPU (<see cref="LightClusters"/>) builds from the same camera, view and lights.
/// </summary>
internal sealed class LightCullPassTestsBuilder : IDisposable
{
    private readonly SceneRendererTestsBuilder _scene = new();
    private readonly List<string> _entities = [];
    private bool _gpu = true;

    public LightCullPassTestsBuilder()
    {
        _scene.WithModel("Quad.glb", static model => model.WithQuad(1).WithBaseColor(Vector4.One));
        _scene.WithTargetSize(32);
    }

    /// <summary>The CPU's clusters, built once <see cref="Render"/> ran.</summary>
    public LightClusters Cpu { get; } = new();

    public ClusterRange[] GpuRanges { get; private set; } = [];

    public uint[] GpuIndices { get; private set; } = [];

    /// <summary>Whether the GPU built the frame's clusters.</summary>
    public bool CulledOnGpu { get; private set; }

    public LightCullPassTestsBuilder WithCamera(string projection)
    {
        _entities.Add($$"""{ "name": "Camera", "components": { "transform": { "position": [0, 2, 12] }, "camera": { "projection": "{{projection}}", "orthographicHeight": 10, "fieldOfView": 50, "nearPlane": 0.5, "farPlane": 40 } } }""");
        return this;
    }

    /// <summary>That many point lights scattered in front of, around and behind the camera, sized from a tenth of a unit to the whole view.</summary>
    public LightCullPassTestsBuilder WithScatteredLights(int count)
    {
        Random random = new(7);
        for (int light = 0; light < count; light++)
        {
            float x = (random.NextSingle() * 30) - 15;
            float y = (random.NextSingle() * 16) - 6;
            float z = (random.NextSingle() * 60) - 40;
            float range = 0.1f + (random.NextSingle() * random.NextSingle() * 12);
            if (light == 0)
            {
                range = 60;
            }

            AddLight(light, new Vector3(x, y, z), range);
        }

        return this;
    }

    /// <summary>That many point lights on one spot, all reaching the whole view.</summary>
    public LightCullPassTestsBuilder WithStackedLights(int count)
    {
        for (int light = 0; light < count; light++)
        {
            AddLight(light, Vector3.Zero, 100);
        }

        return this;
    }

    public LightCullPassTestsBuilder OnCpu()
    {
        _gpu = false;
        return this;
    }

    public uint[] Render()
    {
        _entities.Add("""{ "name": "Quad", "components": { "transform": { "scale": [40, 40, 1] }, "meshRenderer": { "mesh": "Quad.glb" } } }""");
        _scene.WithScene([.. _entities]);
        _scene.WithLight(sunDirection: Vector3.UnitZ, ambient: 0);
        IBuffer? readback = null;
        LightClustersReadbackPass? pass = null;
        _scene.WithRenderer(renderer =>
        {
            BufferDescription description = new(LightCullPass.BufferSize, BufferUsage.CopyDestination, MemoryLocation.Readback);
            renderer.GpuLightClusters = _gpu;
            readback = renderer.Device.CreateBuffer(description);
            pass = new LightClustersReadbackPass(readback);
            renderer.Pipeline.Add(pass);
        });

        uint[] pixels = _scene.Render();
        CulledOnGpu = pass!.Copied;
        Cpu.Build(pass.Camera, pass.View, pass.Lights);
        if (CulledOnGpu)
        {
            byte[] bytes = new byte[LightCullPass.BufferSize];
            readback!.Read(bytes);
            GpuRanges = MemoryMarshal.Cast<byte, ClusterRange>(bytes.AsSpan(0, LightCullPass.IndicesOffset)).ToArray();
            GpuIndices = MemoryMarshal.Cast<byte, uint>(bytes.AsSpan(LightCullPass.IndicesOffset)).ToArray();
        }

        readback!.Dispose();
        return pixels;
    }

    /// <summary>The lights the GPU listed for a cluster, in the order it listed them.</summary>
    public uint[] GpuLights(int cluster)
    {
        ClusterRange range = GpuRanges[cluster];
        return GpuIndices.AsSpan((int)range.Offset, (int)range.Count).ToArray();
    }

    public uint[] CpuLights(int cluster)
    {
        ClusterRange range = Cpu.Ranges[cluster];
        return Cpu.Indices.Slice((int)range.Offset, (int)range.Count).ToArray();
    }

    public void Dispose() => _scene.Dispose();

    private void AddLight(int light, Vector3 position, float range)
    {
        StringBuilder entity = new();
        entity.Append(CultureInfo.InvariantCulture, $$"""{ "name": "Light {{light}}", "components": { "transform": { "position": [{{position.X}}, {{position.Y}}, {{position.Z}}] }, """);
        entity.Append(CultureInfo.InvariantCulture, $$""" "pointLight": { "intensity": 0.01, "range": {{range}} } } }""");
        _entities.Add(entity.ToString());
    }
}
