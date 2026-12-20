using System;
using System.Numerics;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

/// <summary>Whatever the level above writes into the light tables, a frame is drawn: an odd lamp is lit without a shadow or left out.</summary>
public sealed class RendererLightValueTests : IDisposable
{
    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(0.05f, 1)]
    [InlineData(0.1f, 1)]
    [InlineData(0f, 0)]
    [InlineData(-1f, 0)]
    [InlineData(float.NaN, 0)]
    [InlineData(float.PositiveInfinity, 0)]
    public void AShadowedPointLightOfAnOddRangeIsLitWithoutAShadowOrLeftOut(float range, int lit)
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        PlaceFloor();
        PointLight lamp = PointLight.Default();
        lamp.Range = range;
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);

        Action draw = () => _builder.Render();

        draw.Should().NotThrow();
        renderer.Context.LightCount.Should().Be(lit);
        renderer.Context.ShadowViewCount.Should().Be(0, "a shadow's view needs a range beyond twice its near plane");
    }

    [Theory]
    [InlineData(0.05f, 1)]
    [InlineData(0f, 0)]
    [InlineData(-1f, 0)]
    [InlineData(float.NaN, 0)]
    public void AShadowedSpotLightOfAnOddRangeIsLitWithoutAShadowOrLeftOut(float range, int lit)
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        PlaceFloor();
        SpotLight spot = SpotLight.Default();
        spot.Range = range;
        spot.CastsShadows = true;
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        _builder.Scene.SpotLights.Add(new Vector3(0, 1, 0), down, spot);

        Action draw = () => _builder.Render();

        draw.Should().NotThrow();
        renderer.Context.LightCount.Should().Be(lit);
        renderer.Context.ShadowViewCount.Should().Be(0);
    }

    [Theory]
    [InlineData(0f, 1)]
    [InlineData(-10f, 1)]
    [InlineData(float.NaN, 0)]
    public void AShadowedSpotLightWithNoConeIsLitWithoutAShadowOrLeftOut(float outerCone, int lit)
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        PlaceFloor();
        SpotLight spot = SpotLight.Default();
        spot.Range = 3;
        spot.InnerConeAngle = 0;
        spot.OuterConeAngle = outerCone;
        spot.CastsShadows = true;
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        _builder.Scene.SpotLights.Add(new Vector3(0, 1, 0), down, spot);

        Action draw = () => _builder.Render();

        draw.Should().NotThrow();
        renderer.Context.LightCount.Should().Be(lit);
        renderer.Context.ShadowViewCount.Should().Be(0);
    }

    [Fact]
    public void ALightWithANumberThatIsNoneIsLeftOutAndTheOthersStillLight()
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Ambient = 0;
        PlaceFloor();
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 4;
        lamp.Range = 3;
        PointLight noColor = lamp;
        noColor.Color = new Vector3(float.NaN, 1, 1);
        PointLight noIntensity = lamp;
        noIntensity.Intensity = float.PositiveInfinity;
        PointLight noBulb = lamp;
        noBulb.SourceRadius = float.NaN;
        SpotLight spot = SpotLight.Default();
        spot.Range = 3;
        _builder.Scene.PointLights.Add(new Vector3(float.NaN, 1, 0), lamp);
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), noColor);
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), noIntensity);
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), noBulb);
        _builder.Scene.SpotLights.Add(new Vector3(0, 1, 0), new Quaternion(float.NaN, 0, 0, 1), spot);
        _builder.Scene.PointLights.Add(new Vector3(0, 1, 0), lamp);

        uint[] pixels = _builder.Render();

        renderer.Context.LightCount.Should().Be(1, "only the last lamp's numbers are all numbers");
        uint middle = RendererTestsBuilder.Pixel(pixels, RendererTestsBuilder.Size / 2, RendererTestsBuilder.Size / 2);
        RendererTestsBuilder.Red(middle).Should().BeGreaterThan(20, "the whole lamp lights the floor under it");
    }

    private void PlaceFloor()
    {
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
    }
}
