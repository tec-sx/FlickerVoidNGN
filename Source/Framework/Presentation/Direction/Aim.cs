using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction;

/// <summary>The turns a camera takes to look: -Z toward a way with +Y kept up, as the Engine's cameras look.</summary>
public static class Aim
{
    private const float Vertical = 0.9999f;

    /// <summary>
    /// The turn that looks along the way without rolling. Straight up or down, the top of the picture is where the turn looked
    /// before; with no way at all the turn is kept.
    /// </summary>
    public static Quaternion Toward(Vector3 way, Quaternion current)
    {
        float length = way.Length();
        if (length < 1e-6f)
        {
            return current;
        }

        Vector3 forward = way / length;
        Vector3 up = Vector3.UnitY;
        if (MathF.Abs(forward.Y) > Vertical)
        {
            Vector3 back = new Vector3(0, 0, 1);
            if (forward.Y < 0)
            {
                back = new Vector3(0, 0, -1);
            }

            up = Vector3.Transform(back, current);
            if (MathF.Abs(Vector3.Dot(up, forward)) > Vertical)
            {
                up = Vector3.Transform(Vector3.UnitY, current);
            }
        }

        Matrix4x4 world = Matrix4x4.CreateWorld(Vector3.Zero, forward, up);
        Quaternion turn = Quaternion.CreateFromRotationMatrix(world);
        return Quaternion.Normalize(turn);
    }

    /// <summary>The turn of an arm by yaw about +Y and pitch in degrees, a positive pitch looking down.</summary>
    public static Quaternion FromYawPitch(float yaw, float pitch)
    {
        const float Radians = MathF.PI / 180;
        return Quaternion.CreateFromYawPitchRoll(yaw * Radians, -pitch * Radians, 0);
    }

    /// <summary>The heading in degrees of a turn, the way its +Z faces about +Y (0 along +Z, 90 along +X).</summary>
    public static float GetHeading(Quaternion turn)
    {
        Vector3 facing = Vector3.Transform(Vector3.UnitZ, turn);
        return MathF.Atan2(facing.X, facing.Z) * 180 / MathF.PI;
    }
}
