using System;
using System.IO;
using System.Linq;
using System.Numerics;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Viewports;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>
/// The viewport in Paint before a wall of six by four metres, its front at z 0, with the brush and the brick in hand; drags are over an
/// 800 by 600 view that looks straight at the wall from six metres.
/// </summary>
internal sealed class ViewportViewModelPaintTestsBuilder : IDisposable
{
    public const int Width = 800;
    public const int Height = 600;

    public const string Brick = "Engine/Rendering/Materials/Brick.slmat";
    public const string Stone = "Engine/Rendering/Materials/Stone.slmat";

    public const string Wall = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, -0.25] }, \"solid\": { \"box\": [6, 4, 0.5] } }";

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public ViewportViewModel Viewport { get; private set; } = null!;

    public UnsavedContent Content { get; private set; } = null!;

    public PaintMode Mode
    {
        get { return Viewport.Paint; }
    }

    public PaintToolSettings Settings
    {
        get { return ((CoatTool)Viewport.Tools.Paint.Groups[0].Tools[0]).Settings; }
    }

    public ViewportViewModel Build()
    {
        return Build(Wall);
    }

    public ViewportViewModel Build(string entities)
    {
        Viewport = _builder.Build(entities);
        ContentManager disk = new ContentManager(_builder.ContentFolder);
        Content = new UnsavedContent(disk);
        Mode.Coats.Content = Content;
        Viewport.Camera.LookAt(new Vector3(0, 2, 0), 0, 0, 6);
        Viewport.PointerMoved(new Vector2(1, 1), Width, Height);
        Viewport.ChoosePaint();
        Settings.Material = Brick;
        RunFrame();
        return Viewport;
    }

    public Entity Find(string name)
    {
        return Viewport.Scene.Find(name)!;
    }

    /// <summary>How much of a layer lies on a thing at a place of the world, from 0 to 255: the most at the corners of the cell it is in, on the side it faces.</summary>
    public int Read(string name, int layer, Vector3 place, int side)
    {
        Coat? coat = Mode.Coats.FindCoat(Find(name));
        if (coat is null)
        {
            return 0;
        }

        Matrix4x4 world = Viewport.Scene.Game.Transforms.GetWorld(Viewport.Scene.FindShown(Find(name)));
        Vector3 cells = Vector3.Transform(place, coat.GetWorldToCells(in world));
        Vector3 turned = Coat.Turn(side, cells);
        int across = (int)MathF.Floor(turned.X / Coat.CellsAcross);
        int up = (int)MathF.Floor(turned.Y / Coat.CellsAcross);
        int deep = (int)MathF.Floor(turned.Z / Coat.CellsDeep);
        int brick = coat.Find(Coat.KeyOf(side, across, up, deep));
        int channel = brick < 0 ? -1 : coat.FindChannel(brick, layer);
        if (channel < 0)
        {
            return 0;
        }

        int x = (int)(turned.X - (across * Coat.CellsAcross));
        int y = (int)(turned.Y - (up * Coat.CellsAcross));
        int z = (int)(turned.Z - (deep * Coat.CellsDeep));
        int corner = (((z * Coat.CornersAcross) + y) * Coat.CornersAcross) + x;
        return coat.GetSamples(brick)[(corner * Coat.BrickLayers) + channel];
    }

    /// <summary>How much of a layer lies on the front of the wall, at so many metres across and up.</summary>
    public int ReadWall(int layer, float x, float y)
    {
        return Read("Wall", layer, new Vector3(x, y, 0), 4);
    }

    /// <summary>The file a thing's coat names, or empty.</summary>
    public string FindFile(string name)
    {
        return Mode.Coats.FindFile(Find(name));
    }

    public string FullPath(string path)
    {
        return Path.Combine(_builder.ContentFolder, path);
    }

    /// <summary>Holds the button where the view shows the place for the seconds, a frame each sixtieth, and lets go.</summary>
    public void Hold(Vector3 place, float seconds)
    {
        PressAt(place);
        Wait(seconds);
        Viewport.PointerReleased();
    }

    public void Wait(float seconds)
    {
        int frames = (int)MathF.Round(seconds * 60);
        for (int i = 0; i < frames; i++)
        {
            Update();
        }
    }

    public void PressAt(Vector3 place)
    {
        Vector2 pixel = Project(place);
        Viewport.PointerMoved(pixel, Width, Height);
        Viewport.PointerPressed(pixel, Width, Height, false, false);
    }

    public void MoveTo(Vector3 place)
    {
        Viewport.PointerMoved(Project(place), Width, Height);
        Update();
    }

    /// <summary>Drags from one place to another in so many frames.</summary>
    public void Drag(Vector3 from, Vector3 to, int frames)
    {
        PressAt(from);
        for (int i = 1; i <= frames; i++)
        {
            MoveTo(Vector3.Lerp(from, to, (float)i / frames));
        }

        Viewport.PointerReleased();
    }

    public void Press(ViewportKey key, ChordModifiers modifiers = ChordModifiers.None)
    {
        Viewport.KeyPressed(key, ViewportButtons.None, modifiers);
    }

    public void Update()
    {
        Viewport.Update(default, 1f / 60, Height);
    }

    /// <summary>Takes the last step back and shows it.</summary>
    public void Undo()
    {
        Viewport.Scene.History.Undo();
        RunFrame();
    }

    public void Redo()
    {
        Viewport.Scene.History.Redo();
        RunFrame();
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

        RunFrame();
        return count;
    }

    public string[] ListUnsaved()
    {
        return Content.UnsavedPaths.ToArray();
    }

    public void RunFrame()
    {
        Viewport.Scene.ShowChanges();
        Viewport.Scene.Game.RunFrame();
        Update();
    }

    public string ReadSavedScene()
    {
        return _builder.ReadSavedScene();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private Vector2 Project(Vector3 place)
    {
        return Viewport.Camera.Project(place, Width, Height);
    }
}
