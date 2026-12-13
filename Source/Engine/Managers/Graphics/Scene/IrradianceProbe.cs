using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// The light arriving at a point from every direction, as first-order spherical harmonics already convolved for diffuse
/// surfaces: per colour channel, the constant term and the x, y and z terms. 48 bytes, as the shaders read it.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct IrradianceProbe
{
    public Vector4 Red;
    public Vector4 Green;
    public Vector4 Blue;

    /// <summary>A probe that gives every normal the same irradiance.</summary>
    public static IrradianceProbe Even(Vector3 irradiance)
    {
        IrradianceProbe probe = new IrradianceProbe();
        probe.Red = new Vector4(irradiance.X, 0, 0, 0);
        probe.Green = new Vector4(irradiance.Y, 0, 0, 0);
        probe.Blue = new Vector4(irradiance.Z, 0, 0, 0);
        return probe;
    }

    /// <summary>The irradiance divided by pi that a surface facing the normal gets, so a white surface reflects it as is.</summary>
    public readonly Vector3 Evaluate(Vector3 normal)
    {
        Vector4 basis = new Vector4(1, normal.X, normal.Y, normal.Z);
        float red = Vector4.Dot(Red, basis);
        float green = Vector4.Dot(Green, basis);
        float blue = Vector4.Dot(Blue, basis);
        Vector3 irradiance = new Vector3(red, green, blue);
        return Vector3.Max(irradiance, Vector3.Zero);
    }
}
