using System;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

namespace Straylight.Editor.Core.Tests.Architect;

/// <summary>An empty scene seen from above at an angle in a 640 by 480 view, with the Building tool drawing on its ground on a 0.5 m grid.</summary>
internal sealed class BuildingDrawModeTestsBuilder : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorScene Scene { get; private set; } = null!;

    public EditorCamera Camera { get; } = new EditorCamera();

    public BuildingDrawMode Build()
    {
        Scene = _scene.Open("Scenes/Plot.slscene", string.Empty);
        Camera.LookAt(new Vector3(2, 0, 2), 0.4f, -0.9f, 14);
        float[] steps = new float[] { 0.5f };
        GizmoSnap snap = new GizmoSnap(steps, 0.5f);
        snap.IsOn = true;
        return new BuildingDrawMode(Scene, Camera, snap, 0);
    }

    /// <summary>Where a point of the ground is seen in the view.</summary>
    public Vector2 See(float x, float z)
    {
        Vector3 point = new Vector3(x, 0, z);
        return Camera.Project(point, Width, Height);
    }

    public void Click(BuildingDrawMode mode, float x, float z)
    {
        Vector2 pixel = See(x, z);
        mode.PointerMoved(pixel, Width, Height);
        mode.PointerPressed(pixel, Width, Height);
        mode.PointerReleased();
    }

    public void Dispose()
    {
        _scene.Dispose();
    }
}
