using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>
/// Sorts the frame's lights into the light clusters on the GPU (Shaders/LightCull.hlsl), one group per cluster testing every light
/// against its box, in place of <see cref="LightClusters"/> on the CPU while <see cref="RenderContext.GpuLightClusters"/> is on. Each
/// frame in flight has its own cluster buffer: the ranges first, then each cluster's lights in a span of
/// <see cref="MaxClusterLights"/>, in the order of the frame's lights; a cluster reached by more keeps the first.
/// </summary>
internal sealed class LightCullPass : IRenderPass
{
    public const int MaxClusterLights = 128;
    public const int IndicesOffset = LightClusters.Count * 8;
    public const int BufferSize = IndicesOffset + (LightClusters.Count * MaxClusterLights * sizeof(uint));

    private readonly IGraphicsDevice _device;
    private readonly IPipeline _pipeline;
    private readonly IBuffer?[] _buffers;

    public LightCullPass(IGraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _buffers = new IBuffer?[framesInFlight];
        ComputePipelineDescription description = new()
        {
            ComputeShader = shaders.Load("LightCull", "ComputeMain"),
            Name = "Light cull",
        };
        _pipeline = device.CreateComputePipeline(description);
    }

    public void Prepare(RenderContext context)
    {
        context.LightClusterBuffer = null;
        if (!context.GpuLightClusters)
        {
            return;
        }

        int slot = context.FrameSlot;
        if (_buffers[slot] is null)
        {
            BufferDescription description = new(BufferSize, BufferUsage.ShaderRead | BufferUsage.ShaderWrite | BufferUsage.CopySource) { Name = "Light clusters" };
            _buffers[slot] = _device.CreateBuffer(description);
        }

        context.LightClusterBuffer = _buffers[slot];
    }

    public void Execute(RenderContext context)
    {
        if (context.LightClusterBuffer is not { } clusters)
        {
            return;
        }

        Camera camera = context.Camera;
        CameraView view = context.View;
        ClusterSlicing slicing = ClusterSlicing.Of(camera);
        uint logarithmic = 0;
        if (slicing.Logarithmic)
        {
            logarithmic = 1;
        }

        Matrix4x4 matrix = view.View;
        Vector2 extent = new(1 / view.Projection.M11, 1 / view.Projection.M22);
        Vector4 viewX = new(matrix.M11, matrix.M21, matrix.M31, matrix.M41);
        Vector4 viewY = new(matrix.M12, matrix.M22, matrix.M32, matrix.M42);
        Vector4 viewZ = new(matrix.M13, matrix.M23, matrix.M33, matrix.M43);
        LightCullConstants constants = new(
            context.FrameBuffer,
            clusters.BindlessIndex,
            (uint)context.LightBounds.Count,
            logarithmic,
            camera.NearPlane,
            camera.FarPlane,
            extent,
            viewX,
            viewY,
            viewZ);
        ICommandList commands = context.Commands;
        commands.Barrier(clusters, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        commands.PushConstants(constants);
        commands.Dispatch(LightClusters.Count);
        commands.Barrier(clusters, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        foreach (IBuffer? buffer in _buffers)
        {
            buffer?.Dispose();
        }

        _pipeline.Dispose();
    }
}
