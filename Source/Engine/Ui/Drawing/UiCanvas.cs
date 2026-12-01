using System.Numerics;
using System.Runtime.InteropServices;

using FlickerVoid.Engine.Graphics.Buffers;
using FlickerVoid.Engine.Graphics.Commands;
using FlickerVoid.Engine.Graphics.Devices;
using FlickerVoid.Engine.Graphics.Pipelines;
using FlickerVoid.Engine.Graphics.Samplers;
using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Engine.Ui.Text;

namespace FlickerVoid.Engine.Ui.Drawing;

/// <summary>
/// Draws a draw list over a target: the quads go into a texture the canvas keeps, the size of the target, only in frames where the
/// list changed (one draw call, blended as Skia blends, in display colours), and the texture is blended over the target every frame,
/// as the interface's surface is. A frame writes only what changed into the buffers of the next of three slots: a slot keeps the quads
/// it was given until they change, so turning or moving a placement writes only the placements. Glyphs come from its atlas.
/// </summary>
public sealed class UiCanvas : IDisposable
{
    public const int FramesInFlight = 3;

    private const PixelFormat Format = PixelFormat.Rgba8UNorm;

    private readonly IGraphicsDevice _device;
    private readonly IPipeline _quadPipeline;
    private readonly IPipeline _compositePipeline;
    private readonly ISampler _clampSampler;
    private readonly ISampler _wrapSampler;
    private readonly bool _linearOutput;
    private readonly Slot[] _slots = [new(), new(), new()];
    private ITexture? _texture;
    private DrawList? _drawn;
    private int _drawnQuadVersion = -1;
    private int _drawnPlacementVersion = -1;
    private int _slot;

    public UiCanvas(IGraphicsDevice device, ShaderLibrary shaders, PixelFormat targetFormat)
    {
        _device = device;
        _linearOutput = targetFormat is PixelFormat.Bgra8UNormSrgb or PixelFormat.Rgba8UNormSrgb;
        GraphicsPipelineDescription quads = new()
        {
            VertexShader = shaders.Load("UiCanvas", "VertexMain"),
            PixelShader = shaders.Load("UiCanvas", "PixelMain"),
            ColorFormats = [Format],
            CullMode = CullMode.None,
            Blend = BlendMode.Premultiplied,
            Name = "Ui canvas quads",
        };
        _quadPipeline = device.CreateGraphicsPipeline(quads);
        GraphicsPipelineDescription composite = new()
        {
            VertexShader = shaders.Load("GameUi", "VertexMain"),
            PixelShader = shaders.Load("GameUi", "PixelMain"),
            ColorFormats = [targetFormat],
            CullMode = CullMode.None,
            Blend = BlendMode.Premultiplied,
            Name = "Ui canvas",
        };
        _compositePipeline = device.CreateGraphicsPipeline(composite);
        _clampSampler = device.CreateSampler(new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Clamp));
        _wrapSampler = device.CreateSampler(new SamplerDescription(SamplerFilter.Linear, SamplerAddressMode.Wrap));
        Glyphs = new GlyphAtlas(device);
    }

    /// <summary>The glyphs the canvas's text is drawn from.</summary>
    public GlyphAtlas Glyphs { get; }

    /// <summary>What the last <see cref="Draw"/> did.</summary>
    public UiCanvasCounts LastFrame { get; private set; }

    /// <summary>Draws the list over the target, which keeps what it shows; leaves the target in the RenderTarget state.</summary>
    public void Draw(ICommandList commands, ITexture target, DrawList list)
    {
        Glyphs.Upload(commands);
        int width = target.Description.Width;
        int height = target.Description.Height;
        bool resized = EnsureTexture(width, height);
        bool changed = resized || !ReferenceEquals(list, _drawn) || list.QuadVersion != _drawnQuadVersion || list.PlacementVersion != _drawnPlacementVersion;
        LastFrame = default;
        if (changed)
        {
            Redraw(commands, list);
        }

        if (list.Quads.Length == 0)
        {
            return;
        }

        ITexture texture = _texture!;
        commands.Barrier(target, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(target)]);
        commands.SetViewport(new Viewport(0, 0, width, height));
        commands.SetScissor(0, 0, width, height);
        commands.SetPipeline(_compositePipeline);
        uint linear = _linearOutput ? 1u : 0u;
        commands.PushConstants(new GameUiConstants(texture.BindlessIndex, linear, 0, 0, 0));
        commands.Draw(3);
        commands.EndRendering();
    }

    public void Dispose()
    {
        foreach (Slot slot in _slots)
        {
            slot.Quads?.Dispose();
            slot.Placements?.Dispose();
        }

        Glyphs.Dispose();
        _texture?.Dispose();
        _clampSampler.Dispose();
        _wrapSampler.Dispose();
        _compositePipeline.Dispose();
        _quadPipeline.Dispose();
    }

    private void Redraw(ICommandList commands, DrawList list)
    {
        _drawn = list;
        _drawnQuadVersion = list.QuadVersion;
        _drawnPlacementVersion = list.PlacementVersion;
        ReadOnlySpan<UiQuad> quads = list.Quads;
        ITexture texture = _texture!;
        int width = texture.Description.Width;
        int height = texture.Description.Height;
        int quadsWritten = 0;
        int placementsWritten = 0;
        if (quads.Length > 0)
        {
            _slot = (_slot + 1) % FramesInFlight;
            Slot slot = _slots[_slot];
            if (!ReferenceEquals(slot.List, list) || slot.QuadVersion != list.QuadVersion)
            {
                ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(quads);
                slot.Quads = Write(slot.Quads, bytes, "Ui canvas quads");
                quadsWritten = quads.Length;
            }

            if (!ReferenceEquals(slot.List, list) || slot.PlacementVersion != list.PlacementVersion)
            {
                ReadOnlySpan<UiPlacement> placements = list.Placements;
                ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(placements);
                slot.Placements = Write(slot.Placements, bytes, "Ui canvas placements");
                placementsWritten = placements.Length;
            }

            slot.List = list;
            slot.QuadVersion = list.QuadVersion;
            slot.PlacementVersion = list.PlacementVersion;
        }

        commands.Barrier(texture, ResourceState.RenderTarget);
        commands.BeginRendering([new ColorTarget(texture, LoadAction.Clear, Vector4.Zero)]);
        if (quads.Length > 0)
        {
            Slot slot = _slots[_slot];
            commands.SetViewport(new Viewport(0, 0, width, height));
            commands.SetScissor(0, 0, width, height);
            commands.SetPipeline(_quadPipeline);

            // Pixels run down from the top left, but this engine's clip space is y-up.
            Vector2 scale = new(2f / width, -2f / height);
            Vector2 translate = new(-1, 1);
            UiCanvasConstants constants = new(scale, translate, slot.Quads!.BindlessIndex, slot.Placements!.BindlessIndex, _clampSampler.BindlessIndex, _wrapSampler.BindlessIndex);
            commands.PushConstants(constants);
            commands.Draw(quads.Length * 6);
        }

        commands.EndRendering();
        commands.Barrier(texture, ResourceState.ShaderRead);
        LastFrame = new UiCanvasCounts(quadsWritten, placementsWritten, true);
    }

    private IBuffer Write(IBuffer? buffer, ReadOnlySpan<byte> data, string name)
    {
        if (buffer is null || buffer.Description.Size < data.Length)
        {
            buffer?.Dispose();
            uint fitted = BitOperations.RoundUpToPowerOf2((uint)data.Length);
            long size = Math.Max(4096, fitted);
            BufferDescription description = new(size, BufferUsage.ShaderRead, MemoryLocation.Upload) { Name = $"{name} {_slot}" };
            buffer = _device.CreateBuffer(description);
        }

        buffer.Write(data);
        return buffer;
    }

    /// <summary>Makes the texture the target's size; returns whether it is new.</summary>
    private bool EnsureTexture(int width, int height)
    {
        ITexture? texture = _texture;
        if (texture is not null && texture.Description.Width == width && texture.Description.Height == height)
        {
            return false;
        }

        texture?.Dispose();
        TextureDescription description = new(width, height, Format, TextureUsage.ShaderRead | TextureUsage.RenderTarget) { Name = "Ui canvas" };
        _texture = _device.CreateTexture(description);
        return true;
    }

    /// <summary>The buffers of one frame slot and the versions of the list they hold.</summary>
    private sealed class Slot
    {
        public IBuffer? Quads { get; set; }

        public IBuffer? Placements { get; set; }

        public DrawList? List { get; set; }

        public int QuadVersion { get; set; } = -1;

        public int PlacementVersion { get; set; } = -1;
    }
}
