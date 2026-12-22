using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Lights;

/// <summary>Builds the mood whose one directional light is picked: the default mood unless told otherwise.</summary>
internal sealed class DirectionalLightTestsBuilder
{
    private readonly LightingMood _mood = new LightingMood();

    /// <summary>Puts the sun in a direction from the ground; the mood keeps the way its light travels, the opposite.</summary>
    public DirectionalLightTestsBuilder WithSunAt(Vector3 towardSun)
    {
        _mood.SunDirection = Vector3.Normalize(-towardSun);
        return this;
    }

    public DirectionalLightTestsBuilder WithMoonAt(Vector3 towardMoon)
    {
        _mood.MoonDirection = Vector3.Normalize(-towardMoon);
        return this;
    }

    public DirectionalLightTestsBuilder WithSun(Vector3 color, float intensity)
    {
        _mood.SunColor = color;
        _mood.SunIntensity = intensity;
        return this;
    }

    public DirectionalLightTestsBuilder WithMoon(Vector3 color, float intensity)
    {
        _mood.MoonColor = color;
        _mood.MoonIntensity = intensity;
        return this;
    }

    public LightingMood Build()
    {
        return _mood;
    }
}
