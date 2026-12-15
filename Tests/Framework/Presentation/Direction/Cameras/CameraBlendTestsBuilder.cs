using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;

namespace Straylight.Framework.Presentation.Direction.Tests.Cameras;

public sealed class CameraBlendTestsBuilder
{
    /// <summary>A picture through a lens of that field, from the place, turned by the heading in degrees about +Y.</summary>
    public CameraSetup Perspective(float fieldOfView, Vector3 position, float heading)
    {
        CameraProjection lens = CameraProjection.Perspective(fieldOfView, 0.1f, 100);
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading * MathF.PI / 180);
        return CameraSetup.FromPose(in lens, position, turn);
    }

    public CameraSetup Orthographic(float height, float near, float far)
    {
        CameraProjection lens = CameraProjection.Orthographic(height, near, far);
        return CameraSetup.FromPose(in lens, Vector3.Zero, Quaternion.Identity);
    }

    /// <summary>The turn about +Y in degrees that takes -Z to where the rotation looks.</summary>
    public static float HeadingOf(Quaternion rotation)
    {
        Vector3 ahead = Vector3.Transform(-Vector3.UnitZ, rotation);
        return MathF.Atan2(-ahead.X, -ahead.Z) * 180 / MathF.PI;
    }

    public static bool Close(Matrix4x4 a, Matrix4x4 b)
    {
        Matrix4x4 difference = a - b;
        float most = 0;
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                most = MathF.Max(most, MathF.Abs(difference[row, column]));
            }
        }

        return most < 1e-4f;
    }
}
