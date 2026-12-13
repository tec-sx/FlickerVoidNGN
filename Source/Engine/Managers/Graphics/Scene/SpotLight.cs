using System.Numerics;

using Straylight.Engine.Managers.Graphics.Textures;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>Light shining in a cone along its -Z, full inside the inner angle and fading out to the outer one.</summary>
public struct SpotLight
{
    public Vector3 Color;

    /// <summary>Scales the colour, as a <see cref="PointLight"/>'s does.</summary>
    public float Intensity;

    /// <summary>How far the light reaches, in world units.</summary>
    public float Range;

    /// <summary>The angle in degrees between the cone's axis and its edge of full light.</summary>
    public float InnerConeAngle;

    /// <summary>The angle in degrees between the cone's axis and its outer edge, where the light has faded out.</summary>
    public float OuterConeAngle;

    /// <summary>The radius of the bulb or flame, as a <see cref="PointLight"/>'s.</summary>
    public float SourceRadius;

    public bool CastsShadows;

    /// <summary>A picture that tints the light like a slide in a projector, filling the outer cone with +X to the right and +Y up; none lights it evenly.</summary>
    public TextureHandle Cookie;

    /// <summary>A white light of intensity 1 reaching 5 units in a cone of 20 to 30 degrees, casting no shadows.</summary>
    public static SpotLight Default()
    {
        SpotLight light = new SpotLight();
        light.Color = Vector3.One;
        light.Intensity = 1;
        light.Range = 5;
        light.InnerConeAngle = 20;
        light.OuterConeAngle = 30;
        light.SourceRadius = 0.05f;
        return light;
    }
}
