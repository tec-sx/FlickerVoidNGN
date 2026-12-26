using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Buffers;
using Straylight.Engine.Graphics.Commands;
using Straylight.Engine.Graphics.Pipelines;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Painting;

/// <summary>
/// A texture a paint list is drawn into and kept in, clear where nothing lies, drawn again only when the list or the size changed. It
/// may be laid over a picture, as the interface is, or be what a material shows, as a sign in the world is.
/// </summary>
public sealed class PaintSurface : IDisposable
{
    private readonly PaintRenderer _renderer;
    private readonly string _name;
    private readonly List<GpuBuffer?> _lists = new List<GpuBuffer?>();
    private readonly ColorTarget[] _target = new ColorTarget[1];
    private GpuTexture? _texture;
    private PaintList? _list;
    private int _version = -1;
    private PaintArea _live;
    private bool _disposed;

    public PaintSurface(PaintRenderer renderer, string name)
    {
        _renderer = renderer;
        _name = name;
    }

    /// <summary>The last drawing, or null before the first.</summary>
    public GpuTexture? Texture
    {
        get
        {
            return _texture;
        }
    }

    /// <summary>Whether the last <see cref="Draw"/> drew anything, so the texture is another picture than before.</summary>
    public bool Drew { get; private set; }

    /// <summary>Whether the last <see cref="Draw"/> drew all of the list again.</summary>
    public bool Redrew { get; private set; }

    /// <summary>
    /// Draws the list into <see cref="Texture"/> at the size when either is not what it was, in the frame's commands, and leaves the
    /// texture readable by shaders. The live area is drawn again though nothing changed, as what it shows is another picture each
    /// frame. The slot is the frame's (<c>RenderContext.FrameSlot</c>), whose last frame the GPU is done with.
    /// </summary>
    public GpuTexture Draw(CommandList commands, int width, int height, PaintList list, in PaintArea live, int slot)
    {
        bool isResized = EnsureTexture(Math.Max(width, 1), Math.Max(height, 1));
        width = _texture!.Description.Width;
        height = _texture.Description.Height;
        Redrew = isResized || list != _list || list.Version != _version;
        Drew = true;
        PaintArea area = new PaintArea(0, 0, width, height);
        LoadAction load = LoadAction.Clear;
        if (!Redrew)
        {
            // Once more where something moved last, for it stopped there.
            area = PaintArea.Join(live, _live);
            area = area.Cut(width, height);
            load = LoadAction.Load;
            if (area.IsNone)
            {
                Drew = false;
                return _texture;
            }
        }

        _live = live;
        _list = list;
        _version = list.Version;
        commands.Barrier(_texture, ResourceState.RenderTarget);
        _target[0] = new ColorTarget(_texture, load);
        commands.BeginRendering(_target);
        if (!Redrew)
        {
            commands.ClearColor(area.X, area.Y, area.Width, area.Height, Vector4.Zero);
        }

        if (list.ShapeCount > 0)
        {
            DrawShapes(commands, list, area, slot);
        }

        commands.EndRendering();
        commands.Barrier(_texture!, ResourceState.ShaderRead);
        return _texture!;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_texture is not null)
        {
            _texture.Dispose();
        }

        for (int i = 0; i < _lists.Count; i++)
        {
            GpuBuffer? buffer = _lists[i];
            if (buffer is not null)
            {
                buffer.Dispose();
            }
        }
    }

    private void DrawShapes(CommandList commands, PaintList list, in PaintArea area, int slot)
    {
        ReadOnlySpan<byte> shapes = MemoryMarshal.AsBytes(list.Shapes);
        ReadOnlySpan<byte> groups = MemoryMarshal.AsBytes(list.Groups);
        ReadOnlySpan<byte> clips = MemoryMarshal.AsBytes(list.Clips);
        ReadOnlySpan<byte> fills = MemoryMarshal.AsBytes(list.Fills);
        ReadOnlySpan<byte> warps = MemoryMarshal.AsBytes(list.Warps);
        int groupsAt = shapes.Length;
        int clipsAt = groupsAt + groups.Length;
        int fillsAt = clipsAt + clips.Length;
        int warpsAt = fillsAt + fills.Length;
        GpuBuffer buffer = GetBuffer(slot, warpsAt + warps.Length);
        buffer.Write(shapes);
        buffer.Write(groups, groupsAt);
        if (clips.Length > 0)
        {
            buffer.Write(clips, clipsAt);
        }

        if (fills.Length > 0)
        {
            buffer.Write(fills, fillsAt);
        }

        if (warps.Length > 0)
        {
            buffer.Write(warps, warpsAt);
        }

        GpuBuffer outlines = _renderer.SendOutlines();
        int width = _texture!.Description.Width;
        int height = _texture.Description.Height;
        Viewport viewport = new Viewport(0, 0, width, height);
        commands.SetViewport(viewport);
        commands.SetScissor(area.X, area.Y, area.Width, area.Height);
        GpuPipeline pipeline = _renderer.Pipeline;
        if (list.WarpCount > 0)
        {
            pipeline = _renderer.WarpPipeline;
        }

        commands.SetPipeline(pipeline);
        PaintConstants constants = default;
        constants.Scale = new Vector2(2f / width, -2f / height);
        constants.List = buffer.BindlessIndex;
        constants.Outlines = outlines.BindlessIndex;
        constants.Groups = (uint)groupsAt;
        constants.Clips = (uint)clipsAt;
        constants.Fills = (uint)fillsAt;
        constants.Warps = (uint)warpsAt;
        constants.Seconds = list.Seconds;
        commands.PushConstants(constants);
        commands.Draw(list.ShapeCount * 6);
    }

    /// <summary>The slot's buffer, made larger when the list outgrew it.</summary>
    private GpuBuffer GetBuffer(int slot, int size)
    {
        while (_lists.Count <= slot)
        {
            _lists.Add(null);
        }

        GpuBuffer? buffer = _lists[slot];
        if (buffer is not null && buffer.Description.Size >= size)
        {
            return buffer;
        }

        if (buffer is not null)
        {
            buffer.Dispose();
        }

        uint rounded = Math.Max(BitOperations.RoundUpToPowerOf2((uint)size), 4096);
        BufferDescription description = new BufferDescription(rounded, BufferUsage.ShaderRead, MemoryLocation.Upload);
        description.Name = _name + " list " + slot;
        buffer = _renderer.Device.CreateBuffer(description);
        _lists[slot] = buffer;
        return buffer;
    }

    private bool EnsureTexture(int width, int height)
    {
        if (_texture is not null && _texture.Description.Width == width && _texture.Description.Height == height)
        {
            return false;
        }

        if (_texture is not null)
        {
            _texture.Dispose();
        }

        TextureUsage usage = TextureUsage.RenderTarget | TextureUsage.ShaderRead | TextureUsage.CopySource;
        TextureDescription description = new TextureDescription(width, height, PaintRenderer.Format, usage);
        description.Name = _name;
        _texture = _renderer.Device.CreateTexture(description);
        return true;
    }
}
