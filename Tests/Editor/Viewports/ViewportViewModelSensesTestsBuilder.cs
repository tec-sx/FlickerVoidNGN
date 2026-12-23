using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Senses;
using Straylight.Editor.Viewports;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>The viewport over a floor with a keeper at its middle looking along Z and a wall 4 m before it at the right; seen in an 800 by 600 view.</summary>
internal sealed class ViewportViewModelSensesTestsBuilder : IDisposable
{
    public const int Width = 800;
    public const int Height = 600;

    private const string Scene = """
        { "id": "0000000000000001", "name": "Floor", "transform": { "position": [0, -0.5, 0] }, "solid": { "box": [20, 0.5, 20] } },
        { "id": "0000000000000002", "name": "Wall", "transform": { "position": [-4, 1.5, 4] }, "solid": { "box": [1.5, 1.5, 0.2] } },
        { "id": "0000000000000003", "name": "Keeper", "transform": {}, "perceiver": { "sightRange": 10, "hearingRange": 6 }, "senses": {} },
        { "id": "0000000000000004", "name": "Lamp", "transform": { "position": [3, 4, 3] }, "pointLight": { "intensity": 60, "range": 20 } }
        """;

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public ViewportViewModel Viewport { get; private set; } = null!;

    public Entity Keeper { get; private set; } = null!;

    /// <summary>The keeper selected, seen from above.</summary>
    public ViewportViewModel Build()
    {
        Viewport = _builder.Build(Scene);
        Keeper = Viewport.Scene.Find("Keeper")!;
        Viewport.Camera.LookAt(new Vector3(0, 0, 3), 0, -1.54f, 24);
        Viewport.Selection.Select(Keeper);
        return Viewport;
    }

    public Vector2 Find(SightHandleType handle)
    {
        Transform keeper = Viewport.Scene.GetWorldTransform(Keeper);
        SightShape shape = new SightShape(Viewport.Scene, Keeper, in keeper);
        Vector3 place = SightHandles.GetPlace(in shape, handle);
        return Viewport.Camera.Project(place, Width, Height);
    }

    public Vector2 Project(Vector3 place)
    {
        return Viewport.Camera.Project(place, Width, Height);
    }

    public void Drag(Vector2 from, Vector2 to)
    {
        Viewport.PointerMoved(from, Width, Height);
        Viewport.PointerPressed(from, Width, Height, false, false);
        Viewport.PointerMoved((from + to) / 2, Width, Height);
        Viewport.PointerMoved(to, Width, Height);
        Viewport.PointerReleased();
    }

    /// <summary>What they notice, until every square was asked of.</summary>
    public NoticePreview AskAll()
    {
        Viewport.KeyPressed(ViewportKey.N, ViewportButtons.None);
        for (int i = 0; i < 200 && !Viewport.Notice.Field.IsWhole; i++)
        {
            Viewport.Notice.Advance();
        }

        return Viewport.Notice;
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
