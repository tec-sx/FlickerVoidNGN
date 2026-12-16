using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Presentation.Direction;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The editor's own camera: it circles a point it looks at, as a boom does, from above at an angle by default and seen square
/// (orthographic, as the game is); dragging turns it about the point or slides the point, the wheel brings it nearer.
/// </summary>
public sealed class OrbitCamera
{
    public const float LowestPitch = -89;
    public const float HighestPitch = 89;
    public const float NearestDistance = 0.5f;
    public const float SmallestHeight = 0.5f;
    public const float ZoomStep = 1.15f;

    public Vector3 Target = Vector3.Zero;

    /// <summary>The way it looks from, in degrees about +Y, as a boom's yaw.</summary>
    public float Yaw = 45;

    /// <summary>How far above the point it looks down from, in degrees.</summary>
    public float Pitch = 35;

    public float Distance = 30;

    public bool Orthographic = true;

    /// <summary>The height the picture shows when seen square, in metres.</summary>
    public float Height = 15;

    public float FieldOfView = 50;

    public float NearPlane = 0.1f;

    public float FarPlane = 500;

    public Quaternion Rotation
    {
        get { return Aim.FromYawPitch(Yaw, Pitch); }
    }

    public Vector3 Position
    {
        get
        {
            Vector3 arm = Vector3.Transform(Vector3.UnitZ, Rotation);
            return Target + (arm * Distance);
        }
    }

    /// <summary>Turns about the point by degrees.</summary>
    public void Orbit(float yawDegrees, float pitchDegrees)
    {
        Yaw = Yaw + yawDegrees;
        Pitch = Math.Clamp(Pitch + pitchDegrees, LowestPitch, HighestPitch);
    }

    /// <summary>Slides the point across the picture by fractions of its height, right and up.</summary>
    public void Pan(float right, float up)
    {
        float span = GetSpan();
        Quaternion rotation = Rotation;
        Vector3 across = Vector3.Transform(Vector3.UnitX, rotation);
        Vector3 above = Vector3.Transform(Vector3.UnitY, rotation);
        Target = Target - (across * (right * span)) - (above * (up * span));
    }

    /// <summary>Brings the picture nearer by wheel notches, or farther by negative ones.</summary>
    public void Zoom(float notches)
    {
        float scale = MathF.Pow(ZoomStep, -notches);
        Height = MathF.Max(SmallestHeight, Height * scale);
        Distance = MathF.Max(NearestDistance, Distance * scale);
    }

    /// <summary>Looks at the point from as far as it takes to see something of the size.</summary>
    public void Frame(Vector3 point, float size)
    {
        Target = point;
        float fitted = MathF.Max(size * 2, SmallestHeight * 4);
        Height = fitted;
        Distance = MathF.Max(fitted * 2, NearestDistance * 4);
    }

    /// <summary>The ray through a pixel of a picture of the size, from the near plane, as the game's pointer casts it.</summary>
    public Ray GetRay(Vector2 pixel, int width, int height)
    {
        float across = ((2 * pixel.X) / width) - 1;
        float upward = 1 - ((2 * pixel.Y) / height);
        float aspect = (float)width / height;
        Quaternion rotation = Rotation;
        Vector3 right = Vector3.Transform(Vector3.UnitX, rotation);
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        Vector3 position = Position;
        if (Orthographic)
        {
            float half = Height * 0.5f;
            Vector3 side = right * (across * half * aspect);
            Vector3 lift = up * (upward * half);
            Vector3 near = forward * NearPlane;
            return new Ray(position + side + lift + near, forward);
        }

        float spread = MathF.Tan(FieldOfView * (MathF.PI / 360));
        Vector3 sideways = right * (across * spread * aspect);
        Vector3 raised = up * (upward * spread);
        Vector3 direction = Vector3.Normalize(forward + sideways + raised);
        return new Ray(position, direction);
    }

    /// <summary>Where a point is seen in a picture of the size, in pixels from the top left; false for a point behind the camera.</summary>
    public bool TryGetPixel(Vector3 point, int width, int height, out Vector2 pixel)
    {
        pixel = default;
        Quaternion rotation = Rotation;
        Vector3 right = Vector3.Transform(Vector3.UnitX, rotation);
        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, rotation);
        Vector3 offset = point - Position;
        float depth = Vector3.Dot(offset, forward);
        if (depth <= NearPlane)
        {
            return false;
        }

        float aspect = (float)width / height;
        float halfHeight = Height * 0.5f;
        if (!Orthographic)
        {
            halfHeight = depth * MathF.Tan(FieldOfView * (MathF.PI / 360));
        }

        float across = Vector3.Dot(offset, right) / (halfHeight * aspect);
        float upward = Vector3.Dot(offset, up) / halfHeight;
        pixel = new Vector2((across + 1) * 0.5f * width, (1 - upward) * 0.5f * height);
        return true;
    }

    public CameraSetup ToSetup()
    {
        CameraProjection projection;
        if (Orthographic)
        {
            projection = CameraProjection.Orthographic(Height, NearPlane, FarPlane);
        }
        else
        {
            projection = CameraProjection.Perspective(FieldOfView, NearPlane, FarPlane);
        }

        Vector3 position = Position;
        Quaternion rotation = Rotation;
        return CameraSetup.FromPose(in projection, position, rotation);
    }

    private float GetSpan()
    {
        if (Orthographic)
        {
            return Height;
        }

        const float Radians = MathF.PI / 180;
        float half = MathF.Tan(FieldOfView * Radians * 0.5f);
        return 2 * Distance * half;
    }
}
