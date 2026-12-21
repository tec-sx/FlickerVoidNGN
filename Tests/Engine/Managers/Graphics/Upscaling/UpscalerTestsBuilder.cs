using System.Numerics;
using System.Runtime.InteropServices;

using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Managers.Graphics.Upscaling;
using Straylight.Engine.Services.Logging;

namespace Straylight.Engine.Managers.Graphics.Tests.Upscaling;

/// <summary>
/// Creates a device with validation and DLSS on, skipping the test without Vulkan 1.3 or, unless asked to leave DLSS out or to
/// stand in for it, without DLSS (a GPU that has none, or the DLSS library not built beside the tests), or without Ray
/// Reconstruction when asked for it; upscales flat frames and reads the output back. Disposing it fails the test on any error the
/// device logged.
/// </summary>
internal sealed class UpscalerTestsBuilder : IDisposable
{
    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private readonly Log _log;
    private readonly List<IDisposable> _created = new List<IDisposable>();
    private GraphicsFeatures _features = GraphicsFeatures.Dlss;
    private bool _standIn;
    private GraphicsDevice? _device;

    public UpscalerTestsBuilder()
    {
        LogOptions options = new LogOptions();
        options.Outputs = new ILogOutput[] { _output };
        _log = new Log(options);
    }

    /// <summary>Creates the device without DLSS, as on a GPU that has none.</summary>
    public UpscalerTestsBuilder WithoutDlss()
    {
        _features = GraphicsFeatures.None;
        return this;
    }

    /// <summary>Creates the device with Ray Reconstruction too, skipping the test where it has none.</summary>
    public UpscalerTestsBuilder WithRayReconstruction()
    {
        _features = GraphicsFeatures.Dlss | GraphicsFeatures.RayReconstruction;
        return this;
    }

    /// <summary>Creates the device with the upscaler that stands in for DLSS where the device has none.</summary>
    public UpscalerTestsBuilder WithStandIn()
    {
        _standIn = true;
        return this;
    }

    public GraphicsDevice Build()
    {
        if (_device != null)
        {
            return _device;
        }

        GraphicsDeviceOptions options = new GraphicsDeviceOptions();
        options.Validation = true;
        options.Features = _features;
        options.StandInUpscaler = _standIn;
        options.PipelineCacheFolder = null;
        try
        {
            _device = new GraphicsDevice(options, _log.Category("Graphics"));
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_features != GraphicsFeatures.None && (_device.Features & GraphicsFeatures.Dlss) == 0)
        {
            Assert.Skip(_device.AdapterName + " has no DLSS, or the DLSS library (Source/Native/Dlss) was not built.");
        }

        if ((_features & GraphicsFeatures.RayReconstruction) != 0 && (_device.Features & GraphicsFeatures.RayReconstruction) == 0)
        {
            Assert.Skip(_device.AdapterName + " has no DLSS Ray Reconstruction, or its runtime is not beside the tests.");
        }

        return _device;
    }

    public Upscaler? CreateUpscaler(UpscaleMode mode, int outputWidth, int outputHeight)
    {
        UpscalerDescription description = new UpscalerDescription(mode, outputWidth, outputHeight);
        return CreateUpscaler(description);
    }

    public Upscaler? CreateUpscaler(UpscalerDescription description)
    {
        GraphicsDevice device = Build();
        Upscaler? upscaler = device.CreateUpscaler(description);
        if (upscaler != null)
        {
            _created.Add(upscaler);
        }

        return upscaler;
    }

    /// <summary>
    /// Upscales a frame of one color with nothing drawn in it and nothing moving, and reads the output back; a denoising upscaler is
    /// told the frame shows a white floor facing the camera, as rough as can be.
    /// </summary>
    public Vector4[] UpscaleFlat(Upscaler upscaler, Vector4 color)
    {
        GraphicsDevice device = Build();
        int width = upscaler.RenderWidth;
        int height = upscaler.RenderHeight;
        GpuTexture scene = CreateFlat(device, width, height, color, "Scene", TextureUsage.CopySource);
        TextureDescription depthDescription = new TextureDescription(width, height, PixelFormat.Depth32Float, TextureUsage.ShaderRead | TextureUsage.DepthStencil);
        depthDescription.Name = "Depth";
        GpuTexture depth = Keep(device.CreateTexture(depthDescription));
        TextureDescription motionDescription = new TextureDescription(width, height, PixelFormat.Rg16Float, TextureUsage.ShaderRead);
        motionDescription.Name = "Motion";
        byte[] still = new byte[width * height * 4];
        GpuTexture motion = Keep(device.CreateTexture(motionDescription, still));
        UpscalerDescription upscaled = upscaler.Description;
        TextureUsage outputUsage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite | TextureUsage.CopySource | TextureUsage.CopyDestination;
        TextureDescription outputDescription = new TextureDescription(upscaled.OutputWidth, upscaled.OutputHeight, PixelFormat.Rgba16Float, outputUsage);
        outputDescription.Name = "Upscaled";
        GpuTexture output = Keep(device.CreateTexture(outputDescription));

        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(depth, ResourceState.DepthWrite);
        DepthTarget clear = new DepthTarget(depth, LoadAction.Clear, 1);
        commands.BeginRendering(ReadOnlySpan<ColorTarget>.Empty, clear);
        commands.EndRendering();
        commands.Barrier(depth, ResourceState.ShaderRead);
        commands.Barrier(scene, ResourceState.ShaderRead);
        commands.Barrier(motion, ResourceState.ShaderRead);
        commands.Barrier(output, ResourceState.ShaderWrite);
        UpscaleInputs inputs = new UpscaleInputs();
        inputs.Color = scene;
        inputs.Depth = depth;
        inputs.Motion = motion;
        inputs.Output = output;
        inputs.Exposure = 1;
        inputs.Reset = true;
        if (upscaled.Denoises)
        {
            inputs.HasGuides = true;
            inputs.Guides.DiffuseAlbedo = CreateFlat(device, width, height, Vector4.One, "Diffuse albedo", TextureUsage.None);
            inputs.Guides.SpecularAlbedo = CreateFlat(device, width, height, Vector4.Zero, "Specular albedo", TextureUsage.None);
            inputs.Guides.NormalRoughness = CreateFlat(device, width, height, new Vector4(0, 0, 1, 1), "Normals", TextureUsage.None);
            inputs.Guides.WorldToView = Matrix4x4.Identity;
            inputs.Guides.ViewToClip = Matrix4x4.CreateOrthographic(width, height, 0.1f, 10);
        }

        upscaler.Upscale(commands, inputs);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();
        return ReadColors(device, output);
    }

    public void Dispose()
    {
        for (int index = _created.Count - 1; index >= 0; index--)
        {
            _created[index].Dispose();
        }

        if (_device != null)
        {
            _device.Dispose();
        }

        _log.Flush();
        List<string> errors = new List<string>();
        for (int index = 0; index < _output.Count; index++)
        {
            if (_output.GetLevel(index) >= LogLevel.Error)
            {
                errors.Add(new string(_output.GetText(index)));
            }
        }

        _log.Dispose();
        errors.Should().BeEmpty("the device logged no errors");
    }

    /// <summary>An Rgba16Float texture of one color the shaders read.</summary>
    private GpuTexture CreateFlat(GraphicsDevice device, int width, int height, Vector4 color, string name, TextureUsage extra)
    {
        Half[] texels = new Half[width * height * 4];
        for (int index = 0; index < texels.Length; index += 4)
        {
            texels[index] = (Half)color.X;
            texels[index + 1] = (Half)color.Y;
            texels[index + 2] = (Half)color.Z;
            texels[index + 3] = (Half)color.W;
        }

        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba16Float, TextureUsage.ShaderRead | extra);
        description.Name = name;
        Span<Half> span = texels.AsSpan();
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(span);
        return Keep(device.CreateTexture(description, bytes));
    }

    /// <summary>Copies an Rgba16Float texture to the CPU.</summary>
    private static Vector4[] ReadColors(GraphicsDevice device, GpuTexture texture)
    {
        TextureDescription description = texture.Description;
        int pitch = description.Format.GetCopyRowPitch(description.Width);
        BufferDescription readbackDescription = new BufferDescription((long)pitch * description.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        using GpuBuffer readback = device.CreateBuffer(readbackDescription);
        using CommandList commands = device.CreateCommandList();
        commands.Begin();
        commands.Barrier(texture, ResourceState.CopySource);
        commands.CopyTextureToBuffer(texture, readback, 0);
        commands.End();
        device.Submit(commands);
        device.WaitIdle();

        Vector4[] colors = new Vector4[description.Width * description.Height];
        byte[] row = new byte[description.Width * 8];
        for (int y = 0; y < description.Height; y++)
        {
            readback.Read(row, (long)y * pitch);
            ReadOnlySpan<Half> halves = MemoryMarshal.Cast<byte, Half>(row);
            for (int x = 0; x < description.Width; x++)
            {
                int first = x * 4;
                Vector4 pixel = new Vector4((float)halves[first], (float)halves[first + 1], (float)halves[first + 2], (float)halves[first + 3]);
                colors[(y * description.Width) + x] = pixel;
            }
        }

        return colors;
    }

    private T Keep<T>(T resource)
        where T : IDisposable
    {
        _created.Add(resource);
        return resource;
    }
}
