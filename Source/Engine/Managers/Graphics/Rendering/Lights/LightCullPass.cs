using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Rendering.Lights;

/// <summary>
/// Sorts the frame's lights into the light clusters on the GPU (LightCull.hlsl), one group per cluster testing every light against
/// its box, in place of <see cref="LightClusters"/> on the CPU while <see cref="Renderer.GpuLightClusters"/> is on. Each frame in
/// flight has its own cluster buffer: the ranges first, then each cluster's lights in a span of <see cref="MaxClusterLights"/>, in the
/// order of the frame's lights; a cluster reached by more keeps the first.
/// </summary>
internal sealed class LightCullPass : IDisposable
{
    public const int MaxClusterLights = 128;
    public const int IndicesOffset = LightClusters.Count * 8;
    public const int BufferSize = IndicesOffset + (LightClusters.Count * MaxClusterLights * sizeof(uint));

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _pipeline;
    private readonly GpuBuffer?[] _buffers;

    public LightCullPass(GraphicsDevice device, ShaderLibrary shaders, int framesInFlight)
    {
        _device = device;
        _buffers = new GpuBuffer?[framesInFlight];
        ShaderBytecode shader = shaders.Load("LightCull", "ComputeMain");
        ComputePipelineDescription description = new ComputePipelineDescription(shader);
        description.Name = "Light cull";
        _pipeline = device.CreateComputePipeline(description);
    }

    /// <summary>Hands the context this frame's cluster buffer when the GPU sorts the lights, before the frame is written.</summary>
    public void Prepare(RenderContext context)
    {
        context.LightClusterBuffer = null;
        if (!context.GpuLightClusters)
        {
            return;
        }

        int slot = context.FrameSlot;
        GpuBuffer? buffer = _buffers[slot];
        if (buffer == null)
        {
            BufferUsage usage = BufferUsage.ShaderRead | BufferUsage.ShaderWrite;
            BufferDescription description = new BufferDescription(BufferSize, usage);
            description.Name = "Light clusters";
            buffer = _device.CreateBuffer(description);
            _buffers[slot] = buffer;
        }

        context.LightClusterBuffer = buffer;
    }

    public void Execute(RenderContext context)
    {
        GpuBuffer? clusters = context.LightClusterBuffer;
        if (clusters == null)
        {
            return;
        }

        CameraProjection lens = context.Camera.Projection;
        CameraView view = context.View;
        ClusterSlicing slicing = ClusterSlicing.Of(lens);
        Matrix4x4 matrix = view.View;
        LightCullConstants constants = new LightCullConstants();
        constants.Frame = context.FrameBuffer;
        constants.Output = clusters.BindlessIndex;
        constants.LightCount = (uint)context.LightCount;
        constants.Logarithmic = 0;
        if (slicing.Logarithmic)
        {
            constants.Logarithmic = 1;
        }

        constants.Near = lens.NearPlane;
        constants.Far = lens.FarPlane;
        constants.Extent = new Vector2(1 / view.Projection.M11, 1 / view.Projection.M22);
        constants.ViewX = new Vector4(matrix.M11, matrix.M21, matrix.M31, matrix.M41);
        constants.ViewY = new Vector4(matrix.M12, matrix.M22, matrix.M32, matrix.M42);
        constants.ViewZ = new Vector4(matrix.M13, matrix.M23, matrix.M33, matrix.M43);
        CommandList commands = context.Commands;
        commands.Barrier(clusters, ResourceState.ShaderWrite);
        commands.SetPipeline(_pipeline);
        commands.PushConstants(constants);
        commands.Dispatch(LightClusters.Count);
        commands.Barrier(clusters, ResourceState.ShaderRead);
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _buffers.Length; slot++)
        {
            GpuBuffer? buffer = _buffers[slot];
            if (buffer != null)
            {
                buffer.Dispose();
            }

            _buffers[slot] = null;
        }

        _pipeline.Dispose();
    }
}
