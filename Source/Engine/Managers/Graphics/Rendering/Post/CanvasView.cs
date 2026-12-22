using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>
/// Where the flat canvas lies on the screen: how many pixels high its image is, and how far the camera has panned along its
/// right and up in pixels. An orthographic camera moves everything by the same pixels, so the canvas slides and scales with
/// the world and stays under the paint. The pan is the camera's position along its own right and up, so a camera turning
/// where it stands leaves the canvas still; a perspective camera always does.
/// </summary>
internal readonly struct CanvasView
{
    /// <summary>The orthographic height at which the image repeats its tiling's times up the screen.</summary>
    public const float ReferenceHeight = 10;

    public readonly float ImageHeight;
    public readonly float PanRight;
    public readonly float PanUp;

    public CanvasView(float imageHeight, float panRight, float panUp)
    {
        ImageHeight = imageHeight;
        PanRight = panRight;
        PanUp = panUp;
    }

    public static CanvasView From(in CameraView view, in CameraProjection lens, int height, float tiling)
    {
        float imageHeight = height / Math.Max(tiling, 0.01f);
        if (lens.Kind != ProjectionKind.Orthographic || lens.OrthographicHeight <= 0)
        {
            return new CanvasView(imageHeight, 0, 0);
        }

        Matrix4x4 world;
        Matrix4x4.Invert(view.View, out world);
        Vector3 right = new Vector3(world.M11, world.M12, world.M13);
        Vector3 up = new Vector3(world.M21, world.M22, world.M23);
        Vector3 position = world.Translation;
        float pixelsPerUnit = height / lens.OrthographicHeight;
        float panRight = Vector3.Dot(position, right) * pixelsPerUnit;
        float panUp = Vector3.Dot(position, up) * pixelsPerUnit;
        float zoomedHeight = imageHeight * ReferenceHeight / lens.OrthographicHeight;
        return new CanvasView(zoomedHeight, panRight, panUp);
    }
}
