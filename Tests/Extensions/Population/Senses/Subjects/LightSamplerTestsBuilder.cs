using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Tests.Subjects;

/// <summary>A sampler over a render scene and a mood filled by hand, by night with no ambient light unless the test sets some.</summary>
public sealed class LightSamplerTestsBuilder : IDisposable
{
    private readonly SensesExtensionTestsBuilder _senses = new SensesExtensionTestsBuilder().Build();

    public LightSamplerTestsBuilder()
    {
        Mood.Ambient = 0;
        Mood.SunIntensity = 0;
        Sampler = new LightSampler(_senses.Game.Physics, _senses.Senses.Settings);
    }

    public RenderScene Scene { get; } = new RenderScene();

    public LightingMood Mood { get; } = new LightingMood();

    public LightSampler Sampler { get; }

    public SensesSettings Settings
    {
        get
        {
            return _senses.Senses.Settings;
        }
    }

    public LightSamplerTestsBuilder WithPoint(Vector3 place, float intensity, bool castsShadows = false)
    {
        PointLight light = PointLight.Default();
        light.Intensity = intensity;
        light.CastsShadows = castsShadows;
        Scene.PointLights.Add(place, in light);
        return this;
    }

    public LightSamplerTestsBuilder WithWall(Vector3 middle, Vector3 halfSize)
    {
        _senses.Wall(middle, halfSize);
        return this;
    }

    public float Sample(Vector3 point)
    {
        Sampler.SetSource(Scene, Mood);
        return Sampler.SampleLinear(point, Entity.None);
    }

    public void Dispose()
    {
        _senses.Dispose();
    }
}
