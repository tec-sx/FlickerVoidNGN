using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Tests.Subjects;

/// <summary>How light a place is, by the rows the picture is drawn from.</summary>
public sealed class LightSamplerTests : IDisposable
{
    private readonly LightSamplerTestsBuilder _builder = new LightSamplerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WithNoMoodEveryPlaceIsAsLightAsDay()
    {
        _builder.Sampler.SetSource(null, null);

        _builder.Sampler.SampleLinear(Vector3.Zero, Entity.None).Should().Be(1);
    }

    [Fact]
    public void TheAmbientLightIsLessInARoom()
    {
        _builder.Mood.Ambient = 0.35f;
        _builder.Scene.Indoors.Add(new Vector3(-2, 0, -2), new Vector3(2, 3, 2), 0.2f, 1);

        _builder.Sample(new Vector3(5, 1, 0)).Should().BeApproximately(0.35f, 1e-5f);
        _builder.Sample(new Vector3(0, 1, 0)).Should().BeApproximately(0.07f, 1e-5f);
    }

    [Fact]
    public void ALampGivesWhatTheLightingPassGives()
    {
        _builder.WithPoint(new Vector3(0, 0, 2), 5);

        float window = 1 - (4f / 25 * 4 / 25);
        _builder.Sample(Vector3.Zero).Should().BeApproximately(5 * window * window / 5, 1e-4f);
        _builder.Sample(new Vector3(0, 0, -4)).Should().Be(0);
    }

    [Fact]
    public void ASpotLightsItsConeAlongItsBack()
    {
        SpotLight spot = SpotLight.Default();
        spot.Range = 10;
        _builder.Scene.SpotLights.Add(new Vector3(0, 0, 3), Quaternion.Identity, in spot);

        _builder.Sample(Vector3.Zero).Should().BeGreaterThan(0.09f);
        _builder.Sample(new Vector3(3, 0, 0)).Should().Be(0);
        _builder.Sample(new Vector3(0, 0, 6)).Should().Be(0);
    }

    [Fact]
    public void AWallShadesOnlyALampThatCastsShadows()
    {
        _builder.WithWall(new Vector3(0, 0, 1), new Vector3(1, 1, 0.1f)).WithPoint(new Vector3(0, 0, 2), 5, true);
        _builder.Sample(Vector3.Zero).Should().Be(0);

        _builder.WithPoint(new Vector3(0, 0, 2), 5);
        _builder.Sample(Vector3.Zero).Should().BeGreaterThan(0.9f);
    }

    [Fact]
    public void ALampsOwnPostDoesNotShadeIt()
    {
        _builder.WithWall(new Vector3(0, 0, 2), new Vector3(0.1f, 1, 0.1f)).WithPoint(new Vector3(0, 0, 2.05f), 5, true);

        _builder.Sample(Vector3.Zero).Should().BeGreaterThan(0.9f);
    }

    [Fact]
    public void AWallTowardTheSunShadesAsFarAsTheMoodsShadowsAreDark()
    {
        _builder.Mood.SunIntensity = 1;
        _builder.Mood.SunDirection = new Vector3(0, -1, 0);
        _builder.Sample(Vector3.Zero).Should().BeApproximately(1, 1e-4f);

        _builder.WithWall(new Vector3(0, 10, 0), new Vector3(2, 0.1f, 2));
        _builder.Sample(Vector3.Zero).Should().Be(0);

        _builder.Mood.ShadowDarkness = 0.25f;
        _builder.Sample(Vector3.Zero).Should().BeApproximately(0.75f, 1e-4f);
    }

    [Fact]
    public void ByNightTheMoonLights()
    {
        _builder.Mood.SunIntensity = 1;
        _builder.Mood.SunDirection = new Vector3(0, 1, 0);
        _builder.Mood.MoonDirection = new Vector3(0, -1, 0);

        float moon = _builder.Sample(Vector3.Zero);

        moon.Should().BeInRange(0.1f, 0.25f);
    }

    [Fact]
    public void ALookReadsFromTheDarkestToTheFullestLight()
    {
        _builder.Mood.Ambient = _builder.Settings.DarkLight;
        _builder.Sampler.SetSource(_builder.Scene, _builder.Mood);
        _builder.Sampler.Sample(Vector3.Zero, Entity.None).Should().Be(0);

        _builder.Mood.Ambient = _builder.Settings.FullLight;
        _builder.Sampler.Sample(Vector3.Zero, Entity.None).Should().Be(1);
    }
}
