using System;
using System.Numerics;

using Straylight.Engine.Managers.Graphics.Cameras;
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
