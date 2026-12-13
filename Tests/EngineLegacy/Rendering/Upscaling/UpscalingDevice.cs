using FlickerVoid.EngineLegacy.Graphics.AccelerationStructures;
using FlickerVoid.EngineLegacy.Graphics.Buffers;
using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Graphics.Pipelines;
using FlickerVoid.EngineLegacy.Graphics.Presentation;
using FlickerVoid.EngineLegacy.Graphics.Samplers;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Graphics.Upscaling;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Upscaling;

/// <summary>
/// A device that has DLSS, and Ray Reconstruction where given it, through <see cref="StandInUpscaler"/>s, and draws everything
/// else with the device it wraps.
/// </summary>
internal sealed class UpscalingDevice(IGraphicsDevice device, GraphicsFeatures upscaling) : IGraphicsDevice
{
    /// <summary>The upscalers it made, in order.</summary>
    public List<StandInUpscaler> Upscalers { get; } = [];

    public string AdapterName => device.AdapterName;

    public GraphicsFeatures Features => device.Features | upscaling;

    public GraphicsInfo GetInfo() => device.GetInfo();

    public IBuffer CreateBuffer(in BufferDescription description, ReadOnlySpan<byte> initialData = default) => device.CreateBuffer(description, initialData);

    public ITexture CreateTexture(in TextureDescription description, ReadOnlySpan<byte> initialData = default) => device.CreateTexture(description, initialData);

    public ISampler CreateSampler(in SamplerDescription description) => device.CreateSampler(description);

    public IPipeline CreateGraphicsPipeline(GraphicsPipelineDescription description) => device.CreateGraphicsPipeline(description);

    public IPipeline CreateComputePipeline(ComputePipelineDescription description) => device.CreateComputePipeline(description);

    public IAccelerationStructure CreateBottomLevel(in BottomLevelDescription description) => device.CreateBottomLevel(description);

    public IAccelerationStructure CreateTopLevel(in TopLevelDescription description) => device.CreateTopLevel(description);

    public IUpscaler CreateUpscaler(in UpscalerDescription description)
    {
        StandInUpscaler upscaler = new(device, description);
        Upscalers.Add(upscaler);
        return upscaler;
    }

    public ICommandList CreateCommandList() => device.CreateCommandList();

    public ISwapchain CreateSwapchain(in SwapchainDescription description) => device.CreateSwapchain(description);

    public void Submit(ICommandList commandList) => device.Submit(commandList);

    public void WaitIdle() => device.WaitIdle();

    public void Dispose() => device.Dispose();
}
