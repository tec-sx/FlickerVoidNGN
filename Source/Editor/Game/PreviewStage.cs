using System;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;
using Straylight.Framework.Presentation.Graphics.Views;

using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Framework.Presentation.Graphics;
using Straylight.Framework.Scenes;

using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Game;

/// <summary>
/// A preview drawn by the edited game's own renderer: a scene of the editor's loaded apart on a layer of its own and drawn by a view of
/// its own, one frame a render, read back to the CPU. It follows the game the editor shows, taking itself down from the last one and
/// asking for its scene again in the new one.
/// </summary>
public sealed class PreviewStage : IDisposable
{
    private readonly EditorScene _scene;
    private readonly int _layer;
    private EditorView? _shownBy;
    private Scene? _stage;
    private RenderView? _view;
    private GpuBuffer? _readback;
    private int _pitch;
    private int _width;
    private int _height;

    public PreviewStage(EditorScene scene, int layer)
    {
        _scene = scene;
        _layer = layer;
    }

    /// <summary>The scene loaded apart; null before <see cref="Load"/> in the game shown now.</summary>
    public Scene? Stage
    {
        get { return _stage; }
    }

    /// <summary>
    /// The editor's game to draw in; null while it is played or draws nothing. <paramref name="isNew"/> tells that the game is another
    /// than the last one drawn in, so the preview lays its files and loads its scene again.
    /// </summary>
    public EditorView? Begin(out bool isNew)
    {
        isNew = false;
        EditorView editor = _scene.View;
        if (editor.IsPlaying || editor.Game.Graphics is null)
        {
            return null;
        }

        if (editor != _shownBy)
        {
            TakeDown();
            _shownBy = editor;
            isNew = true;
        }

        return editor;
    }

    /// <summary>Loads the scene apart in the game shown, in place of the one loaded before.</summary>
    public Scene Load(string path)
    {
        EditorView editor = _shownBy!;
        if (_stage is not null)
        {
            editor.Game.Scenes.Unload(_stage);
            _stage = null;
        }

        Scene stage = editor.Game.Scenes.LoadApart(path);
        _stage = stage;
        return stage;
    }

    /// <summary>Draws one frame of the stage, <paramref name="step"/> long by the real clock, in the mood from the camera; null while the game is played.</summary>
    public byte[]? Render(LightingMood mood, CameraSetup camera, int width, int height, TimeSpan step)
    {
        EditorView editor = _shownBy!;
        RenderView view = Resize(editor.Game.Graphics!, width, height);
        view.Mood = mood;
        view.Camera = camera;
        view.Cut = true;
        if (!editor.RenderApart(view, step))
        {
            return null;
        }

        return ReadPixels(view);
    }

    public void Dispose()
    {
        TakeDown();
    }

    /// <summary>Takes the view and the scene down from the game shown last, unless that game is gone already.</summary>
    public void TakeDown()
    {
        if (_shownBy is null)
        {
            return;
        }

        if (_shownBy == _scene.View)
        {
            DestroyView();
            if (_stage is not null)
            {
                _shownBy.Game.Scenes.Unload(_stage);
            }
        }
        else
        {
            _readback?.Dispose();
        }

        _view = null;
        _readback = null;
        _stage = null;
        _shownBy = null;
        _width = 0;
        _height = 0;
    }

    /// <summary>The view at the size, made anew with its readback when the size changed; lit by its own lamps, nothing screen-based on.</summary>
    private RenderView Resize(RenderManager graphics, int width, int height)
    {
        if (_view is not null && _width == width && _height == height)
        {
            return _view;
        }

        DestroyView();
        RenderViewDescription description = new RenderViewDescription(width, height, _layer);
        description.OffScreen = true;
        description.Srgb = true;
        RenderView view = graphics.CreateView(in description);
        view.Enabled = false;
        Renderer main = graphics.MainView.Renderer;
        view.Renderer.RayTracing = main.RayTracing;
        view.Renderer.LocalLights = true;
        view.Renderer.Probes = false;
        view.Renderer.LiveProbes = false;
        view.Renderer.Sky = false;
        view.Renderer.DepthFades = false;
        GpuTexture target = view.Target!;
        TextureDescription texture = target.Description;
        _pitch = texture.Format.GetCopyRowPitch(texture.Width);
        BufferDescription readback = new BufferDescription((long)_pitch * texture.Height, BufferUsage.CopyDestination, MemoryLocation.Readback);
        _readback = view.Renderer.Device.CreateBuffer(in readback);
        _view = view;
        _width = width;
        _height = height;
        return view;
    }

    private byte[] ReadPixels(RenderView view)
    {
        GpuTexture target = view.Target!;
        GraphicsDevice device = view.Renderer.Device;
        GpuBuffer readback = _readback!;
        using (CommandList commands = device.CreateCommandList())
        {
            commands.Begin();
            commands.Barrier(target, ResourceState.CopySource);
            commands.CopyTextureToBuffer(target, readback, 0, 0);
            commands.End();
            device.Submit(commands);
            device.WaitIdle();
        }

        int rowBytes = _width * 4;
        byte[] pixels = new byte[rowBytes * _height];
        for (int y = 0; y < _height; y++)
        {
            Span<byte> row = pixels.AsSpan(y * rowBytes, rowBytes);
            long offset = (long)y * _pitch;
            readback.Read(row, offset);
        }

        return pixels;
    }

    private void DestroyView()
    {
        if (_view is null)
        {
            return;
        }

        RenderManager? graphics = _shownBy!.Game.Graphics;
        _view.Renderer.Device.WaitIdle();
        _readback?.Dispose();
        _readback = null;
        if (graphics is not null)
        {
            graphics.DestroyView(_view);
        }

        _view = null;
    }
}
