using System.Numerics;
using System.Runtime.InteropServices;

using Straylight.Engine.Managers.Graphics.AccelerationStructures;
using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Tools.ShaderCompiler;

namespace Straylight.Engine.Managers.Graphics.Tests.AccelerationStructures;

/// <summary>
/// Creates a Vulkan device with validation on, skipping the test without Vulkan 1.3 or, unless asked to leave them out, without
/// ray queries; builds acceleration structures of a quad on it and traces rays against them with a compute shader. Disposing it
/// fails the test on any error the device logged.
/// </summary>
internal sealed class AccelerationStructureTestsBuilder : IDisposable
{
    /// <summary>The bytes between a quad vertex's positions, as in the renderer's meshes.</summary>
    public const int VertexStride = 32;

    /// <summary>A quad of two triangles from -1 to 1 on x and y.</summary>
    public const int QuadVertexCount = 4;

    public const int QuadIndexCount = 6;

    private const int RaySize = 32;
    private const int HitSize = 8;
    private const int GroupSize = 64;

    private const string TraceSource = """
        RaytracingAccelerationStructure AccelerationStructures[] : register(t0, space5);
        ByteAddressBuffer Buffers[] : register(t0, space2);
        RWByteAddressBuffer RWBuffers[] : register(u0, space2);

        struct TraceConstants
        {
            uint Scene;
            uint Rays;
            uint Hits;
            uint Count;
        };

        [[vk::push_constant]] ConstantBuffer<TraceConstants> Trace : register(b0, space0);

        // Each ray is an origin and a direction (float4s); each hit the instance's id, or ~0 on a miss, and the distance.
        [numthreads(64, 1, 1)]
        void main(uint3 id : SV_DispatchThreadID)
        {
            if (id.x >= Trace.Count)
            {
                return;
            }

            RayDesc ray;
            ray.Origin = Buffers[Trace.Rays].Load<float4>(id.x * 32).xyz;
            ray.Direction = Buffers[Trace.Rays].Load<float4>(id.x * 32 + 16).xyz;
            ray.TMin = 0;
            ray.TMax = 1000;
            RayQuery<RAY_FLAG_NONE> query;
            query.TraceRayInline(AccelerationStructures[Trace.Scene], RAY_FLAG_NONE, 0xFF, ray);
            while (query.Proceed())
            {
            }

            uint2 hit = uint2(0xFFFFFFFF, 0);
            if (query.CommittedStatus() == COMMITTED_TRIANGLE_HIT)
            {
                hit = uint2(query.CommittedInstanceID(), asuint(query.CommittedRayT()));
            }

            RWBuffers[Trace.Hits].Store2(id.x * 8, hit);
        }
        """;

    private readonly GraphicsDeviceTestsBuilder _deviceBuilder = new GraphicsDeviceTestsBuilder();
    private readonly List<IDisposable> _created = new List<IDisposable>();
    private GraphicsFeatures _features = GraphicsFeatures.RayQueries;
    private GraphicsDevice? _device;
    private GpuPipeline? _trace;

    /// <summary>Creates the device without ray queries, as on a GPU that has none.</summary>
    public AccelerationStructureTestsBuilder WithoutRayQueries()
    {
        _features = GraphicsFeatures.None;
        return this;
    }

    public GraphicsDevice Build()
    {
        if (_device is not null)
        {
            return _device;
        }

        _device = _deviceBuilder.WithFeatures(_features).Build();

        if (_features != GraphicsFeatures.None && !_device.Features.HasFlag(GraphicsFeatures.RayQueries))
        {
            Assert.Skip($"{_device.AdapterName} has no ray queries.");
        }

        return _device;
    }

    /// <summary>The quad's triangles with every vertex at the given depth, in a buffer the CPU can rewrite.</summary>
    public BottomLevelGeometry CreateQuad(float depth)
    {
        GraphicsDevice device = Build();
        BufferDescription vertexDescription = new BufferDescription(QuadVertexCount * VertexStride, BufferUsage.AccelerationStructureInput, MemoryLocation.Upload) { Name = "Quad vertices" };
        GpuBuffer vertices = Keep(device.CreateBuffer(vertexDescription));
        MoveQuad(vertices, depth);
        uint[] indices = new uint[] { 0, 1, 2, 0, 2, 3 };
        BufferDescription indexDescription = new BufferDescription(indices.Length * sizeof(uint), BufferUsage.Index | BufferUsage.AccelerationStructureInput) { Name = "Quad indices" };
        GpuBuffer indexBuffer = Keep(device.CreateBuffer(indexDescription, MemoryMarshal.AsBytes(indices.AsSpan())));
        return new BottomLevelGeometry(vertices, QuadVertexCount, VertexStride, indexBuffer, QuadIndexCount);
    }

    /// <summary>Moves every vertex of a quad from <see cref="CreateQuad"/> to the given depth.</summary>
    public static void MoveQuad(GpuBuffer vertices, float depth)
    {
        Vector2[] corners = new Vector2[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        byte[] data = new byte[QuadVertexCount * VertexStride];
        for (int index = 0; index < corners.Length; index++)
        {
            Vector3 position = new Vector3(corners[index], depth);
            MemoryMarshal.Write(data.AsSpan(index * VertexStride), in position);
        }

        vertices.Write(data);
    }

    public GpuAccelerationStructure CreateBottomLevel(bool refittable = false)
    {
        GraphicsDevice device = Build();
        BottomLevelDescription description = new BottomLevelDescription(QuadVertexCount, QuadIndexCount, refittable) { Name = "Quad" };
        return Keep(device.CreateBottomLevel(description));
    }

    public GpuAccelerationStructure CreateTopLevel(int instanceCapacity)
    {
        GraphicsDevice device = Build();
        TopLevelDescription description = new TopLevelDescription(instanceCapacity) { Name = "Scene" };
        return Keep(device.CreateTopLevel(description));
    }

    /// <summary>Records the bottom-level builds, then the top-level build of the instances, and waits for the GPU.</summary>
    public void BuildScene(BottomLevelBuild[] bottomLevels, GpuAccelerationStructure topLevel, params AccelerationStructureInstance[] instances)
    {
        CommandList commands = RecordScene(bottomLevels, topLevel, instances);
        Submit(commands);
    }

    /// <summary>A command list begun with the bottom-level builds and then the top-level build of the instances recorded, not yet submitted.</summary>
    public CommandList RecordScene(BottomLevelBuild[] bottomLevels, GpuAccelerationStructure topLevel, params AccelerationStructureInstance[] instances)
    {
        return RecordScene(bottomLevels, topLevel, 16 << 20, instances);
    }

    /// <summary>The same, building as many at once as that many bytes of scratch hold.</summary>
    public CommandList RecordScene(BottomLevelBuild[] bottomLevels, GpuAccelerationStructure topLevel, ulong scratch, AccelerationStructureInstance[] instances)
    {
        GraphicsDevice device = Build();
        int instanceBytes = Math.Max(instances.Length, 1) * Marshal.SizeOf<AccelerationStructureInstance>();
        BufferDescription description = new BufferDescription(instanceBytes, BufferUsage.AccelerationStructureInput, MemoryLocation.Upload) { Name = "Instances" };
        GpuBuffer instanceBuffer = Keep(device.CreateBuffer(description));
        instanceBuffer.Write(MemoryMarshal.AsBytes(instances.AsSpan()));
        CommandList commands = Keep(device.CreateCommandList());
        commands.Begin();
        commands.ScratchLimit = scratch;
        commands.BuildBottomLevels(bottomLevels);
        commands.BuildTopLevel(topLevel, instanceBuffer, instances.Length);
        return commands;
    }

    /// <summary>Ends and submits a list from <see cref="RecordScene"/> and waits for the GPU.</summary>
    public void Submit(CommandList commands)
    {
        GraphicsDevice device = Build();
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
    }

    /// <summary>Traces each ray against the top-level structure in that bindless slot: the instance hit first and how far along, or a miss.</summary>
    public RayHit[] Trace(uint scene, params (Vector3 Origin, Vector3 Direction)[] rays)
    {
        GraphicsDevice device = Build();
        _trace ??= Keep(CreateTracePipeline(device));
        byte[] rayData = new byte[rays.Length * RaySize];
        for (int index = 0; index < rays.Length; index++)
        {
            Vector4 origin = new Vector4(rays[index].Origin, 1);
            Vector4 direction = new Vector4(rays[index].Direction, 0);
            MemoryMarshal.Write(rayData.AsSpan(index * RaySize), in origin);
            MemoryMarshal.Write(rayData.AsSpan((index * RaySize) + 16), in direction);
        }

        BufferDescription raysDescription = new BufferDescription(rayData.Length, BufferUsage.ShaderRead, MemoryLocation.Upload) { Name = "Rays" };
        using GpuBuffer rayBuffer = device.CreateBuffer(raysDescription);
        rayBuffer.Write(rayData);
        BufferDescription hitsDescription = new BufferDescription(rays.Length * HitSize, BufferUsage.ShaderWrite | BufferUsage.CopySource) { Name = "Hits" };
        using GpuBuffer hits = device.CreateBuffer(hitsDescription);
        BufferDescription readbackDescription = new BufferDescription(rays.Length * HitSize, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();

        commands.Begin();
        commands.Barrier(hits, ResourceState.ShaderWrite);
        commands.SetPipeline(_trace);
        TraceConstants constants = new TraceConstants(scene, rayBuffer.BindlessIndex, hits.BindlessIndex, (uint)rays.Length);
        commands.PushConstants(constants);
        commands.Dispatch((rays.Length + GroupSize - 1) / GroupSize);
        commands.Barrier(hits, ResourceState.CopySource);
        commands.CopyBuffer(hits, 0, readback, 0, rays.Length * HitSize);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        uint[] words = new uint[rays.Length * 2];
        readback.Read(MemoryMarshal.AsBytes(words.AsSpan()));
        RayHit[] found = new RayHit[rays.Length];
        for (int index = 0; index < found.Length; index++)
        {
            uint instance = words[index * 2];
            float distance = BitConverter.UInt32BitsToSingle(words[(index * 2) + 1]);
            found[index] = new RayHit(instance, distance);
        }

        return found;
    }

    public void Dispose()
    {
        for (int index = _created.Count - 1; index >= 0; index--)
        {
            _created[index].Dispose();
        }

        _device?.Dispose();
        _deviceBuilder.Dispose();
    }

    private static GpuPipeline CreateTracePipeline(GraphicsDevice device)
    {
        using DxcShaderCompiler compiler = new DxcShaderCompiler();
        ShaderSource source = new ShaderSource(TraceSource, "main", ShaderStage.Compute);
        ShaderCompileResult result = compiler.Compile(source);
        result.Succeeded.Should().BeTrue(result.Messages);
        ShaderBytecode bytecode = new ShaderBytecode(result.Bytecode);
        ComputePipelineDescription description = new ComputePipelineDescription(bytecode);
        description.Name = "Trace";
        return device.CreateComputePipeline(description);
    }

    private T Keep<T>(T resource)
        where T : IDisposable
    {
        _created.Add(resource);
        return resource;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct TraceConstants(uint Scene, uint Rays, uint Hits, uint Count);
}
