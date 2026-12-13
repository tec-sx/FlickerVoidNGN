using System;
using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Cameras;

/// <summary>A camera's view and projection for one viewport, right-handed with depth from 0 to 1, and their product, worked out once.</summary>
public readonly struct CameraView
{
    public readonly Matrix4x4 View;
    public readonly Matrix4x4 Projection;
    public readonly Matrix4x4 ViewProjection;

    public CameraView(in Matrix4x4 view, in Matrix4x4 projection)
    {
        View = view;
        Projection = projection;
        ViewProjection = view * projection;
    }

    /// <summary>The axis whose dot product with a world position (w 1) is how far in front of the camera it lies: the view's negated third column.</summary>
    public Vector4 DepthAxis
    {
        get
        {
            return new Vector4(-View.M13, -View.M23, -View.M33, -View.M43);
        }
    }

    /// <summary>The view for a viewport of the size; an orthographic one moves in whole pixels, so the scene doesn't shimmer as the camera glides.</summary>
    public static CameraView Create(in CameraSetup camera, int width, int height)
    {
        Matrix4x4 view = camera.View;
        float aspect = (float)width / height;
        CameraProjection lens = camera.Projection;
        Matrix4x4 projection;
        if (lens.Kind == ProjectionKind.Perspective)
        {
            float fieldOfView = float.DegreesToRadians(lens.FieldOfView);
            projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspect, lens.NearPlane, lens.FarPlane);
        }
        else
        {
            float unitsPerPixel = lens.OrthographicHeight / height;
            view.M41 = MathF.Round(view.M41 / unitsPerPixel) * unitsPerPixel;
            view.M42 = MathF.Round(view.M42 / unitsPerPixel) * unitsPerPixel;
            projection = Matrix4x4.CreateOrthographic(lens.OrthographicHeight * aspect, lens.OrthographicHeight, lens.NearPlane, lens.FarPlane);
        }

        return new CameraView(view, projection);
    }

    /// <summary>Where the world point falls on a screen of the size, in pixels from its top left; false when it lies behind the camera.</summary>
    public bool TryProject(Vector3 point, Vector2 size, out Vector2 screen)
    {
        screen = Vector2.Zero;
        Vector4 world = new Vector4(point, 1);
        Vector4 clip = Vector4.Transform(world, ViewProjection);
        if (clip.W <= 1e-5f)
        {
            return false;
        }

        float x = ((clip.X / clip.W) + 1) * 0.5f * size.X;
        float y = (1 - (clip.Y / clip.W)) * 0.5f * size.Y;
        screen = new Vector2(x, y);
        return true;
    }

    /// <summary>The view with its image moved by a jitter in pixels of a viewport that size, right and down, as frames drawn for an upscaler are.</summary>
    public CameraView Jittered(Vector2 jitter, int width, int height)
    {
        Matrix4x4 shift = Matrix4x4.CreateTranslation(2 * jitter.X / width, -2 * jitter.Y / height, 0);
        Matrix4x4 projection = Projection * shift;
        return new CameraView(View, projection);
    }
}
