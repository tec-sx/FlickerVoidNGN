using System.Numerics;

using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Geometry;

namespace FlickerVoid.EngineLegacy.Rendering.Cameras;

/// <summary>A camera's view and projection matrices for one viewport, in System.Numerics' right-handed convention with depth from 0 to 1.</summary>
public readonly record struct CameraView(Matrix4x4 View, Matrix4x4 Projection)
{
    public Matrix4x4 ViewProjection => View * Projection;

    /// <summary>
    /// The axis whose dot product with a world position (w 1) is how far in front of the camera it lies: the view matrix's
    /// negated third column.
    /// </summary>
    public Vector4 DepthAxis => -new Vector4(View.M13, View.M23, View.M33, View.M43);

    /// <summary>
    /// Creates the view from the camera's transform, ignoring its scale. An orthographic view moves in whole pixels, so the
    /// scene doesn't shimmer as the camera glides.
    /// </summary>
    public static CameraView Create(in Camera camera, in Transform transform, int width, int height)
    {
        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(transform.Rotation);
        Matrix4x4 translation = Matrix4x4.CreateTranslation(transform.Position);
        Matrix4x4.Invert(rotation * translation, out Matrix4x4 view);
        float aspect = (float)width / height;

        Matrix4x4 projection;
        switch (camera.Projection)
        {
            case CameraProjection.Perspective:
                float fieldOfView = float.DegreesToRadians(camera.FieldOfView);
                projection = Matrix4x4.CreatePerspectiveFieldOfView(fieldOfView, aspect, camera.NearPlane, camera.FarPlane);
                break;
            default:
                float unitsPerPixel = camera.OrthographicHeight / height;
                view.M41 = MathF.Round(view.M41 / unitsPerPixel) * unitsPerPixel;
                view.M42 = MathF.Round(view.M42 / unitsPerPixel) * unitsPerPixel;
                projection = Matrix4x4.CreateOrthographic(camera.OrthographicHeight * aspect, camera.OrthographicHeight, camera.NearPlane, camera.FarPlane);
                break;
        }

        return new CameraView(view, projection);
    }

    /// <summary>Where the world point falls on a screen of the size, in pixels from its top left; false when it lies behind the camera.</summary>
    public bool TryProject(Vector3 point, Vector2 size, out Vector2 screen)
    {
        screen = Vector2.Zero;
        Vector4 world = new(point, 1);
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

    /// <summary>
    /// The view with its image moved by a jitter in pixels of a viewport that size, right and down, as frames drawn for an
    /// upscaler are; the camera stays where it is, so only the projection moves.
    /// </summary>
    public CameraView Jittered(Vector2 jitter, int width, int height)
    {
        Matrix4x4 shift = Matrix4x4.CreateTranslation(2 * jitter.X / width, -2 * jitter.Y / height, 0);
        Matrix4x4 projection = Projection * shift;
        return this with { Projection = projection };
    }
}

