using System;
using System.IO;
using System.Runtime.InteropServices;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Game;
using Straylight.Editor.Tests;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Services.Logging;

namespace Straylight.Editor.Core.Tests.Overlays;

/// <summary>
/// Draws the overlay over the editor view's picture of a scene, empty unless told, with the grid and sky off (black, as the old editor's
/// empty world), through an editor camera; the picture is read back as RGBA pixels, top row first. Skips the test without a GPU.
/// </summary>
internal sealed class OverlayPassTestsBuilder : IDisposable
{
    public const int TargetSize = 63;

    private EditorView? _view;

    /// <summary>What the scene has, as in its file; set it before the first overlay.</summary>
    public string Entities { get; set; } = string.Empty;

    public EditorCamera Camera { get; } = new EditorCamera();

    /// <summary>The picture with nothing drawn over it, read before the first overlay.</summary>
    public uint Background { get; private set; }

    /// <summary>Each pixel of the picture with nothing drawn over it.</summary>
    public uint[] Empty { get; private set; } = Array.Empty<uint>();

    /// <summary>Fills the overlay for the next render.</summary>
    public OverlayPassTestsBuilder WithOverlay(Action<OverlayBuilder> build)
    {
        EditorView view = GetView();
        OverlayBuilder overlay = view.Overlay;
        overlay.Begin(Camera, TargetSize);
        build(overlay);
        return this;
    }

    public uint[] Render()
    {
        EditorView view = GetView();
        return Draw(view);
    }

    public static (byte Red, byte Green, byte Blue) Channels(uint pixel)
    {
        return ((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16));
    }

    public void Dispose()
    {
        if (_view is not null)
        {
            _view.Dispose();
        }
    }

    private EditorView GetView()
    {
        if (_view is not null)
        {
            return _view;
        }

        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        TestGameSetup setup = new TestGameSetup();
        ILogOutput[] log = Array.Empty<ILogOutput>();
        try
        {
            _view = new EditorView(setup, content, TargetSize, TargetSize, log);
        }
        catch (GraphicsUnavailableException exception)
        {
            setup.Dispose();
            Assert.Skip(exception.Message);
            throw;
        }

        _view.Grid.Visible = false;
        _view.SetSwitch(ViewSwitchType.Sky, false);
        _view.Show("Scenes/Empty.slscene", "{ \"entities\": [" + Entities + "] }");
        _view.Overlay.Begin(Camera, TargetSize);
        uint[] empty = Draw(_view);
        Background = empty[0];
        Empty = empty;
        return _view;
    }

    private uint[] Draw(EditorView view)
    {
        byte[] bytes = new byte[TargetSize * TargetSize * 4];
        view.Render(Camera, bytes);
        uint[] pixels = new uint[TargetSize * TargetSize];
        Span<byte> written = bytes;
        Span<uint> read = MemoryMarshal.Cast<byte, uint>(written);
        read.CopyTo(pixels);
        return pixels;
    }
}
