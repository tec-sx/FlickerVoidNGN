using System;
using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Lens;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Meshes;
using Straylight.Engine.Managers.Graphics.Rendering;
using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering;

public sealed class RendererFlareTests : IDisposable
{
    private const int Size = RendererTestsBuilder.Size;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void MirrorsABrightLightThroughTheMiddleAsAFlareGhost()
    {
        Renderer renderer = BuildBrightSpot(new Vector3(-1.2f, 0, -1.2f));
        uint[] plain = _builder.Render();
        LensFlare flare = OneGhost();
        Flare(renderer, flare, 1);

        uint[] flared = _builder.Render();

        long before = SumRed(plain, 40, 60);
        long after = SumRed(flared, 40, 60);
        after.Should().BeGreaterThan(before, "the ghost mirrors the top-left light into the bottom-right");
    }

    [Fact]
    public void FlaresNothingBelowTheThreshold()
    {
        Renderer renderer = BuildBrightSpot(new Vector3(-1.2f, 0, -1.2f));
        uint[] plain = _builder.Render();
        Flare(renderer, OneGhost(), 1000);

        uint[] flared = _builder.Render();

        flared.Should().Equal(plain, "no light is bright enough to flare");
    }

    [Fact]
    public void RingsALightInTheMiddleWithAHalo()
    {
        Renderer renderer = BuildBrightSpot(Vector3.Zero);
        LensFlare flare = new LensFlare();
        flare.GhostCount = 0;
        flare.HaloRadius = 0.3f;
        flare.HaloWidth = 0.1f;
        flare.HaloChroma = 0;
        flare.HaloIntensity = 0;
        Flare(renderer, flare, 1);
        uint[] plain = _builder.Render();

        flare.HaloIntensity = 1;
        uint[] halo = _builder.Render();

        int before = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(plain, 52, 32));
        int after = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(halo, 52, 32));
        after.Should().BeGreaterThan(before, "the halo rings the bright middle at its radius");
    }

    [Fact]
    public void TintsTheFlareFromTheMiddleToTheEdge()
    {
        Renderer renderer = BuildBrightSpot(new Vector3(-1.2f, 0, -1.2f));
        uint[] plain = _builder.Render();
        LensFlare flare = OneGhost();
        flare.CenterColor = Vector3.One;
        flare.EdgeColor = new Vector3(0, 0, 1);
        Flare(renderer, flare, 1);

        uint[] flared = _builder.Render();

        long red = SumRed(flared, 40, 60) - SumRed(plain, 40, 60);
        long blue = SumBlue(flared, 40, 60) - SumBlue(plain, 40, 60);
        blue.Should().BeGreaterThan(red, "the ghost near the edge takes the edge's blue");
    }

    [Fact]
    public void DrawsAFlaredFrameWithAGlareLikeTheLastWithoutAllocating()
    {
        Renderer renderer = BuildBrightSpot(Vector3.Zero);
        LensFlare flare = new LensFlare();
        flare.GlareIntensity = 1;
        Flare(renderer, flare, 1);
        _builder.RenderFrames(3);

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    /// <summary>A small white patch at the place, lit by a strong lamp just above it, with no sun and no ambient light.</summary>
    private Renderer BuildBrightSpot(Vector3 place)
    {
        Renderer renderer = _builder.Build();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;
        renderer.Mood.Ambient = 0;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, place, 0.1f);
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 60;
        lamp.Range = 1;
        Vector3 above = place + new Vector3(0, 0.3f, 0);
        _builder.Scene.PointLights.Add(above, lamp);
        return renderer;
    }

    /// <summary>A flare of one ghost mirroring the light through the middle, white, without colour split or halo.</summary>
    private static LensFlare OneGhost()
    {
        LensFlare flare = new LensFlare();
        flare.SetGhost(0, -1, Vector3.One);
        flare.GhostCount = 1;
        flare.ChromaShift = 0;
        flare.HaloIntensity = 0;
        return flare;
    }

    private static void Flare(Renderer renderer, LensFlare flare, float threshold)
    {
        renderer.Mood.Flare = flare;
        renderer.Mood.FlareIntensity = 1;
        renderer.Mood.FlareThreshold = threshold;
        renderer.Mood.FlareThresholdRange = 1;
    }

    /// <summary>The red of the square of pixels from <paramref name="from"/> to <paramref name="to"/> on both axes.</summary>
    private static long SumRed(uint[] pixels, int from, int to)
    {
        long sum = 0;
        for (int y = from; y < to; y++)
        {
            for (int x = from; x < to; x++)
            {
                sum += RendererTestsBuilder.Red(pixels[(y * Size) + x]);
            }
        }

        return sum;
    }

    private static long SumBlue(uint[] pixels, int from, int to)
    {
        long sum = 0;
        for (int y = from; y < to; y++)
        {
            for (int x = from; x < to; x++)
            {
                sum += RendererTestsBuilder.Blue(pixels[(y * Size) + x]);
            }
        }

        return sum;
    }
}
