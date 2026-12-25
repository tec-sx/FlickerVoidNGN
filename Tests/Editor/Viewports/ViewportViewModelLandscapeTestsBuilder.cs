using System;
using System.Numerics;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Water;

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

    /// <summary>The editor's content, given to the ground as its window does.</summary>
    public UnsavedContent GiveContent()
    {
        ContentManager disk = new ContentManager(_builder.ContentFolder);
        UnsavedContent content = new UnsavedContent(disk);
        Mode.Ground.Content = content;
        return content;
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
        RunFrame();
        Settle();
        float height;
        Table.TryGetHeight(0, 0, out height).Should().BeTrue();
        return height;
    }

    /// <summary>A frame of the game itself, in which water lays out its course and cuts its bed.</summary>
    public void RunFrame()
    {
        Straylight.Framework.Game game = Viewport.Scene.Game;
        game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
        game.RunFrame();
    }

    /// <summary>Frames of the game until every water's bed is worked out.</summary>
    public WaterTable SettleWater()
    {
        WaterExtension? waters;
        Viewport.Scene.Game.Modules.TryGet(out waters);
        WaterTable table = waters!.Waters;
        for (int i = 0; i < 500; i++)
        {
            RunFrame();
            bool isDone = true;
            for (int row = 0; row < table.Count; row++)
            {
                isDone &= table.IsBaked(row);
            }

            if (isDone && i > 2)
            {
                break;
            }

            Thread.Sleep(5);
        }

        return table;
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

    /// <summary>A round hollow of a metre each four, 5 m deep in the world's middle, in flat ground.</summary>
    public static float Bowl(float x, float z)
    {
        return MathF.Min((MathF.Sqrt((x * x) + (z * z)) / 4) - 5, 0);
    }

    /// <summary>Gives the ground the heights, by a place's x and z.</summary>
    public void Shape(Func<float, float, float> heights)
    {
        TerrainTable table = Table;
        for (int i = 0; i < table.BaseHeights.Length; i++)
        {
            float x = table.Origin.X + (i % table.SamplesX * table.Cell);
            float z = table.Origin.Z + (i / table.SamplesX * table.Cell);
            table.BaseHeights[i] = heights(x, z);
        }

        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Heights);
        Mode.Ground.Lay();
        Settle();
    }

    /// <summary>Stands the camera over the world's middle, so many metres off, looking down at half a right angle.</summary>
    public void LookDown(float distance)
    {
        Viewport.Camera.LookAt(Vector3.Zero, 0, -MathF.PI / 4, distance);
    }

    /// <summary>A click where the view shows the place.</summary>
    public void ClickAt(Vector3 place)
    {
        Click(Find(place));
        Settle();
    }

    public void DragAt(Vector3 from, Vector3 to)
    {
        Update();
        Drag(Find(from), Find(to));
        Viewport.Scene.ShowChanges();
        Update();
    }

    public int CountSteps()
    {
        int count = 0;
        while (Viewport.Scene.History.Undo())
        {
            count++;
        }

        for (int i = 0; i < count; i++)
        {
            Viewport.Scene.History.Redo();
        }

        Viewport.Scene.ShowChanges();
        Update();
        return count;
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

    private Vector2 Find(Vector3 place)
    {
        return Viewport.Camera.Project(place, Width, Height);
    }
}
