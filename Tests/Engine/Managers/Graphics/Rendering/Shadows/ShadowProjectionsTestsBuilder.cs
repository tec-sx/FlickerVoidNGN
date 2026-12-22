using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Shadows;

using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Shadows;

/// <summary>Builds sun shadow projections for a camera at z = 10 looking down -Z, 10 units high or with a 60 degree view.</summary>
internal sealed class ShadowProjectionsTestsBuilder
{
    public const float ShadowDistance = 20;
    public const float CasterReach = 30;

    private CameraProjection _lens = CameraProjection.Orthographic(10, 0.1f, 100);
    private Vector3 _position = new Vector3(0, 0, 10);
    private Bounds _world = new Bounds(new Vector3(-1000), new Vector3(1000));

    public ShadowProjectionsTestsBuilder WithProjection(ProjectionKind kind)
    {
        _lens.Kind = kind;
        return this;
    }

    public ShadowProjectionsTestsBuilder WithCameraOffset(Vector3 offset)
    {
        _position += offset;
        return this;
    }

    /// <summary>Without a call, the world reaches far beyond the view.</summary>
    public ShadowProjectionsTestsBuilder WithWorld(Bounds world)
    {
        _world = world;
        return this;
    }

    public Matrix4x4 FitSun(Vector3 sunDirection)
    {
        Matrix4x4 shadow;
        if (!TryFitSun(sunDirection, out shadow))
        {
            throw new InvalidOperationException("The view sees nothing of the world.");
        }

        return shadow;
    }

    public bool TryFitSun(Vector3 sunDirection, out Matrix4x4 shadow)
    {
        CameraView view = BuildView();
        return ShadowProjections.TryFitSun(_lens, view, sunDirection, ShadowDistance, CasterReach, _world, out shadow);
    }

    /// <summary>How many shadow map texels a world unit across the light covers.</summary>
    public static float Detail(Matrix4x4 shadow)
    {
        Vector3 xAxis = new Vector3(shadow.M11, shadow.M21, shadow.M31);
        return xAxis.Length() * ShadowAtlas.SunTileSize / 2;
    }

    /// <summary>The corners of the camera's view, cut at the shadow distance.</summary>
    public List<Vector3> ViewCorners()
    {
        CameraView view = BuildView();
        Matrix4x4 toWorld;
        Matrix4x4.Invert(view.ViewProjection, out toWorld);
        float farDepth = ProjectDepth(view, ShadowDistance);
        List<Vector3> corners = new List<Vector3>();
        for (int index = 0; index < 8; index++)
        {
            float x = -1;
            float y = -1;
            float z = 0;
            if ((index & 1) != 0)
            {
                x = 1;
            }

            if ((index & 2) != 0)
            {
                y = 1;
            }

            if ((index & 4) != 0)
            {
                z = farDepth;
            }

            Vector3 corner = Project(toWorld, new Vector3(x, y, z));
            corners.Add(corner);
        }

        return corners;
    }

    /// <summary>The point after the matrix and the perspective divide.</summary>
    public static Vector3 Project(Matrix4x4 matrix, Vector3 point)
    {
        Vector4 clip = Vector4.Transform(point, matrix);
        return new Vector3(clip.X, clip.Y, clip.Z) / clip.W;
    }

    private static float ProjectDepth(CameraView view, float depth)
    {
        Vector4 point = new Vector4(0, 0, -depth, 1);
        Vector4 clip = Vector4.Transform(point, view.Projection);
        return clip.Z / clip.W;
    }

    private CameraView BuildView()
    {
        CameraSetup camera = CameraSetup.FromPose(_lens, _position, Quaternion.Identity);
        return CameraView.Create(camera, 1600, 900);
    }
}
