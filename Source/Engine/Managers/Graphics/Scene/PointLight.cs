using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>Light shining in every direction from a point, fading out to nothing at its range.</summary>
public struct PointLight
{
    public Vector3 Color;

    /// <summary>Scales the colour; a light one unit away from a surface facing it lights it by intensity / 2.</summary>
    public float Intensity;

    /// <summary>How far the light reaches, in world units.</summary>
    public float Range;

    /// <summary>The radius of the bulb or flame, in world units; traced shadows soften with it, 0 keeps them sharp.</summary>
    public float SourceRadius;

    /// <summary>Whether meshes block its light.</summary>
    public bool CastsShadows;

    /// <summary>A white light of intensity 1 reaching 5 units from a 5 cm bulb, casting no shadows.</summary>
    public static PointLight Default()
    {
        PointLight light = new PointLight();
        light.Color = Vector3.One;
        light.Intensity = 1;
        light.Range = 5;
        light.SourceRadius = 0.05f;
        return light;
    }
}
