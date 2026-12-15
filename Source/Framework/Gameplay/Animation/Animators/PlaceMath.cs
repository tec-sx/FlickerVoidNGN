using System;
using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>What the frame reads of places in the world: a world matrix's scale, and how far a rotation turns about the up axis.</summary>
internal static class PlaceMath
{
    /// <summary>The lengths of the matrix's three axes, which a transform's scales multiply into.</summary>
    public static Vector3 GetScale(in Matrix4x4 world)
    {
        float x = MathF.Sqrt((world.M11 * world.M11) + (world.M12 * world.M12) + (world.M13 * world.M13));
        float y = MathF.Sqrt((world.M21 * world.M21) + (world.M22 * world.M22) + (world.M23 * world.M23));
        float z = MathF.Sqrt((world.M31 * world.M31) + (world.M32 * world.M32) + (world.M33 * world.M33));
        return new Vector3(x, y, z);
    }

    /// <summary>The radians the rotation turns the forward axis (+Z) about the up axis, as a mover's yaw counts them.</summary>
    public static float GetYaw(Quaternion rotation)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, rotation);
        if ((forward.X * forward.X) + (forward.Z * forward.Z) < 1e-12f)
        {
            return 0;
        }

        return MathF.Atan2(forward.X, forward.Z);
    }
}
