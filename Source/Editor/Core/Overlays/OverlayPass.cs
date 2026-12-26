using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Core.Overlays;

/// <summary>
/// Draws the overlay over the finished image, in front of everything: its triangles, then its icons. Only lines on surfaces are hidden
/// by the scene, whose depth it reads at the render size. Add it last. Each frame's triangles and icons go to buffers of that frame's
/// slot, grown when they don't fit.
/// </summary>
public sealed class OverlayPass : IRenderPass
{
    /// <summary>Where the editor's shaders and icons are built to, among the game's content.</summary>
    public const string Folder = "Editor";

    private readonly GraphicsDevice _device;
    private readonly GpuPipeline _shapes;
    private readonly GpuPipeline _iconPipeline;
    private readonly GpuSampler _sampler;
    private readonly Dictionary<EditorIcon, GpuTexture> _iconTextures = new Dictionary<EditorIcon, GpuTexture>();
    private readonly List<GpuBuffer?> _vertexBuffers = new List<GpuBuffer?>();
    private readonly List<GpuBuffer?> _iconBuffers = new List<GpuBuffer?>();
    private readonly List<OverlayIconData> _iconData = new List<OverlayIconData>();
    private readonly ColorTarget[] _target = new ColorTarget[1];

    /// <summary>Creates the pass with the shaders and the icons the content build put in <see cref="Folder"/>, the icons as &lt;icon&gt;.dds.</summary>
    public OverlayPass(GraphicsDevice device, ResourceManager resources, PixelFormat colorFormat)
    {
        _device = device;
        ShaderLibrary shaders = new ShaderLibrary(resources, Folder);
        PixelFormat[] formats = new PixelFormat[] { colorFormat };
        ShaderBytecode vertex = shaders.Load("Overlay", "VertexMain");
        ShaderBytecode pixel = shaders.Load("Overlay", "PixelMain");
        GraphicsPipelineDescription shapes = new GraphicsPipelineDescription(vertex, pixel, formats);
        shapes.CullMode = CullMode.None;
        shapes.Blend = BlendMode.AlphaBlend;
        shapes.Name = "Overlay";
        _shapes = device.CreateGraphicsPipeline(shapes);
        ShaderBytecode iconVertex = shaders.Load("Icon", "VertexMain");
        ShaderBytecode iconPixel = shaders.Load("Icon", "PixelMain");
        GraphicsPipelineDescription icons = new GraphicsPipelineDescription(iconVertex, iconPixel, formats);
        icons.CullMode = CullMode.None;
        icons.Blend = BlendMode.AlphaBlend;
        icons.Name = "Overlay icons";
        _iconPipeline = device.CreateGraphicsPipeline(icons);
        SamplerDescription sampler = new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp);
        _sampler = device.CreateSampler(sampler);
        EditorIcon[] all = Enum.GetValues<EditorIcon>();
        for (int index = 0; index < all.Length; index++)
        {
            _iconTextures[all[index]] = LoadIcon(resources, all[index]);
        }
    }

    public string Name
    {
        get { return "Overlay"; }
    }

    /// <summary>What the next frames draw; fill it before rendering.</summary>
    public OverlayBuilder Overlay { get; } = new OverlayBuilder();

    public void Prepare(RenderContext context)
    {
    }

    public void Execute(RenderContext context)
    {
        ReadOnlySpan<OverlayVertex> vertices = Overlay.Vertices;
        ReadOnlySpan<OverlayIcon> icons = Overlay.Icons;
        if (vertices.Length == 0 && icons.Length == 0)
        {
            return;
        }

        int slot = context.FrameSlot;
        CommandList commands = context.Commands;
        GpuTexture output = context.ColorTarget;
        GpuTexture depth = context.Targets.Depth;
        commands.Barrier(depth, ResourceState.ShaderRead);
        commands.Barrier(output, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(output, LoadAction.Load);
        commands.BeginRendering(_target);
        Viewport viewport = new Viewport(0, 0, context.Width, context.Height);
        commands.SetViewport(viewport);
        commands.SetScissor(0, 0, context.Width, context.Height);
        Matrix4x4 viewProjection = context.View.ViewProjection;
        if (vertices.Length > 0)
        {
            ReadOnlySpan<byte> vertexBytes = MemoryMarshal.AsBytes(vertices);
            GpuBuffer buffer = Upload(_vertexBuffers, slot, vertexBytes, "Overlay");
            commands.SetPipeline(_shapes);
            OverlayConstants constants = new OverlayConstants();
            constants.ViewProjection = viewProjection;
            constants.Vertices = buffer.BindlessIndex;
            constants.Depth = depth.BindlessIndex;
            constants.DepthScale = new Vector2(context.RenderWidth, context.RenderHeight) / new Vector2(context.Width, context.Height);
            commands.PushConstants(constants);
            commands.Draw(vertices.Length);
        }

        if (icons.Length > 0)
        {
            ReadOnlySpan<OverlayIconData> data = BuildIconData(icons);
            ReadOnlySpan<byte> iconBytes = MemoryMarshal.AsBytes(data);
            GpuBuffer buffer = Upload(_iconBuffers, slot, iconBytes, "Overlay icons");
            commands.SetPipeline(_iconPipeline);
            Vector2 targetSize = new Vector2(context.Width, context.Height);
            IconConstants constants = new IconConstants(viewProjection, buffer.BindlessIndex, _sampler.BindlessIndex, targetSize);
            commands.PushConstants(constants);
            commands.Draw(icons.Length * 6);
        }

        commands.EndRendering();
    }

    public void Dispose()
    {
        Release(_vertexBuffers);
        Release(_iconBuffers);
        foreach (GpuTexture texture in _iconTextures.Values)
        {
            texture.Dispose();
        }

        _sampler.Dispose();
        _iconPipeline.Dispose();
        _shapes.Dispose();
    }

    private GpuTexture LoadIcon(ResourceManager resources, EditorIcon icon)
    {
        string path = Folder + "/Icons/" + icon.ToString() + DdsFile.Extension;
        byte[] file = resources.ReadBytes(path);
        TextureDescription description;
        string? problem;
        if (!DdsFile.TryRead(file, out description, out problem))
        {
            throw new ResourceException(path, path + ": " + problem, null);
        }

        description.Usage = TextureUsage.ShaderRead;
        description.Name = icon.ToString() + " icon";
        ReadOnlySpan<byte> data = new ReadOnlySpan<byte>(file, DdsFile.HeaderSize, file.Length - DdsFile.HeaderSize);
        return _device.CreateTexture(in description, data);
    }

    private ReadOnlySpan<OverlayIconData> BuildIconData(ReadOnlySpan<OverlayIcon> icons)
    {
        _iconData.Clear();
        for (int index = 0; index < icons.Length; index++)
        {
            OverlayIcon icon = icons[index];
            GpuTexture texture = _iconTextures[icon.Icon];
            _iconData.Add(new OverlayIconData(icon.Position, EditorIcons.SizePixels, icon.Color, texture.BindlessIndex));
        }

        return CollectionsMarshal.AsSpan(_iconData);
    }

    private static void Release(List<GpuBuffer?> buffers)
    {
        for (int index = 0; index < buffers.Count; index++)
        {
            GpuBuffer? buffer = buffers[index];
            if (buffer is not null)
            {
                buffer.Dispose();
            }
        }

        buffers.Clear();
    }

    private GpuBuffer Upload(List<GpuBuffer?> buffers, int slot, ReadOnlySpan<byte> bytes, string name)
    {
        while (buffers.Count <= slot)
        {
            buffers.Add(null);
        }

        GpuBuffer? buffer = buffers[slot];
        if (buffer is null || buffer.Description.Size < bytes.Length)
        {
            // The device releases a disposed buffer only after the GPU finishes the work already submitted, which may still read it.
            if (buffer is not null)
            {
                buffer.Dispose();
            }

            long capacity = (long)BitOperations.RoundUpToPowerOf2((ulong)bytes.Length);
            BufferDescription description = new BufferDescription(capacity, BufferUsage.ShaderRead, MemoryLocation.Upload);
            description.Name = name + " " + slot;
            buffer = _device.CreateBuffer(in description);
            buffers[slot] = buffer;
        }

        buffer.Write(bytes, 0);
        return buffer;
    }
}
