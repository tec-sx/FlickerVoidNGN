using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>The viewport in Landscape, over a scene of a lamp, with or without a flat ground of 256 m; drags are over an 800 by 600 view.</summary>
internal sealed class ViewportViewModelLandscapeTestsBuilder : IDisposable
{
    public const int Width = 800;
    public const int Height = 600;

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public ViewportViewModel Viewport { get; private set; } = null!;

    public LandscapeMode Mode
    {
        get { return Viewport.Landscape; }
    }

    public TerrainTable Table
    {
        get { return Mode.Ground.Table!; }
    }

    public static Vector2 Middle
    {
        get { return new Vector2(Width / 2f, Height / 2f); }
    }

    public ViewportViewModel Build()
    {
        Viewport = _builder.Build();
        Viewport.PointerMoved(Middle, Width, Height);
        return Viewport;
    }

    public ViewportViewModel BuildWithGround()
    {
        Build();
        Viewport.ChooseLandscape();
        Viewport.LandscapeTools.SizeIndex = 0;
        Viewport.LandscapeTools.CellIndex = 2;
        Viewport.LandscapeTools.CreateGround();
        Settle();
        return Viewport;
    }

    /// <summary>The height of the ground at the world's middle.</summary>
    public float FindHeight()
    {
        Settle();
        float height;
        Table.TryGetHeight(0, 0, out height).Should().BeTrue();
        return height;
    }

    public void Settle()
    {
        Table.SettleNow();
    }

    /// <summary>Holds the button at the pixel for the seconds, a frame each sixtieth, without letting go.</summary>
    public void Hold(Vector2 pixel, float seconds)
    {
        Viewport.PointerMoved(pixel, Width, Height);
        Viewport.PointerPressed(pixel, Width, Height, false, false);
        int frames = (int)(seconds * 60);
        for (int i = 0; i < frames; i++)
        {
            Update();
        }
    }

    public void Drag(Vector2 from, Vector2 to)
    {
        Viewport.PointerMoved(from, Width, Height);
        Viewport.PointerPressed(from, Width, Height, false, false);
        for (int i = 1; i <= 8; i++)
        {
            Vector2 pixel = Vector2.Lerp(from, to, i / 8f);
            Viewport.PointerMoved(pixel, Width, Height);
            Update();
        }

        Viewport.PointerReleased();
    }

    public void Click(Vector2 pixel)
    {
        Viewport.PointerMoved(pixel, Width, Height);
        Viewport.PointerPressed(pixel, Width, Height, false, false);
        Viewport.PointerReleased();
        Viewport.Scene.ShowChanges();
        Update();
    }

    public void Press(ViewportKey key, ChordModifiers modifiers = ChordModifiers.None)
    {
        Viewport.KeyPressed(key, ViewportButtons.None, modifiers);
    }

    public void Update()
    {
        Viewport.Update(default, 1f / 60, Height);
    }

    public string ReadSavedScene()
    {
        return _builder.ReadSavedScene();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
