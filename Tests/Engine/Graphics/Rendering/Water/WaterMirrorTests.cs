using System.Numerics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Scene;
using static Straylight.Engine.Graphics.Tests.Rendering.Water.WaterPassTestsBuilder;

namespace Straylight.Engine.Graphics.Tests.Rendering.Water;

public sealed class WaterMirrorTests : IDisposable
{
    private static readonly Vector3 Red = new Vector3(0.8f, 0.05f, 0.05f);
    private static readonly Vector3 Green = new Vector3(0.05f, 0.7f, 0.05f);

    private readonly WaterPassTestsBuilder _builder = new WaterPassTestsBuilder();
    private readonly Renderer _renderer;

    public WaterMirrorTests()
    {
        _renderer = _builder.Build();
        _builder.LookFrom(new Vector3(0, 1.2f, 6), 8);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWallBehindTheWaterStandsUpsideDownInIt(bool traced)
    {
        Trace(traced);
        _builder.AddLake(0, 20, 2, Clear);
        _builder.AddBox(new Vector3(-2, 0, -4), new Vector3(2, 0.6f, -3.8f), Red);
        _builder.AddBox(new Vector3(-2, 0.6f, -4), new Vector3(2, 1.8f, -3.8f), Green);

        uint[] pixels = _builder.Render();

        float foot = FindFoot(pixels);
        Vector3 near = ColorAt(pixels, 0.5f, foot + 0.03f, 1);
        Vector3 further = ColorAt(pixels, 0.5f, foot + 0.14f, 1);
        near.X.Should().BeGreaterThan(2 * near.Y);
        further.Y.Should().BeGreaterThan(1.5f * further.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyRaysMirrorWhatThePictureDoesNotShow(bool traced)
    {
        Trace(traced);
        _builder.LookFrom(new Vector3(0, 3, 6), 38);
        _builder.AddLake(0, 20, 2, Clear);
        Vector3 empty = ColorAt(_builder.Render(), 0.5f, 0.2f);
        _builder.AddBox(new Vector3(-6, 1.3f, -8), new Vector3(6, 14, -7.8f), Red);

        Vector3 mirrored = ColorAt(_builder.Render(), 0.5f, 0.2f);

        if (traced)
        {
            mirrored.X.Should().BeGreaterThan(1.3f * empty.X);
            mirrored.Z.Should().BeLessThan(0.7f * empty.Z);
        }
        else
        {
            mirrored.Should().Be(empty);
        }
    }

    [Fact]
    public void ARoofOverTheWaterShadesItWhereNoShadowMapIsDrawn()
    {
        Trace(true);
        _builder.LookDown();
        WaterLookValues murky = Lake;
        murky.Murk = 5;
        murky.Scatter = new Vector3(0.1f, 0.3f, 0.3f);
        _builder.AddLake(0, 20, 2, murky);
        float open = LightOf(ColorAt(_builder.Render(), 0.4f, 0.5f));
        // High over the water's left and seen by no pixel there: its shadow falls aside.
        _builder.AddBox(new Vector3(-4, 6, -1), new Vector3(-2, 6.2f, 3), Red);
        uint[] pixels = _builder.Render();

        float least = open;
        for (float x = 0.05f; x < 0.95f; x += 0.02f)
        {
            Vector3 color = ColorAt(pixels, x, 0.35f);
            least = Math.Min(least, color.X > color.Y ? open : LightOf(color));
        }

        least.Should().BeLessThan(0.75f * open);
    }

    [Fact]
    public void ALampBehindAWallLaysNoHighlightOnTheWater()
    {
        Trace(true);
        _builder.Mood.Ambient = 0;
        _builder.Mood.SunIntensity = 0;
        _builder.Mood.SkyZenith = Vector3.Zero;
        _builder.Mood.SkyHorizon = Vector3.Zero;
        _builder.AddLake(0, 20, 2, Clear);
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 20;
        lamp.Range = 12;
        lamp.CastsShadows = true;
        _builder.Scene.PointLights.Add(new Vector3(0, 1.5f, -3), lamp);
        float open = Brightest(_builder.Render());
        _builder.AddBox(new Vector3(-6, 0, -2.6f), new Vector3(6, 4, -2.4f), new Vector3(0.1f));

        float hidden = Brightest(_builder.Render());

        open.Should().BeGreaterThan(2 * hidden);
    }

    private void Trace(bool traced)
    {
        if (traced)
        {
            _builder.TraceRays();
        }
    }

    // Down the picture's middle: the last row the wall's lower red fills on the way to the water, as a share of the picture.
    private static float FindFoot(uint[] pixels)
    {
        for (int row = 1; row < Height; row++)
        {
            Vector3 above = ColorOf(pixels[((row - 1) * Width) + (Width / 2)]);
            Vector3 color = ColorOf(pixels[(row * Width) + (Width / 2)]);
            bool wasRed = above.X > 3 * above.Y;
            if (wasRed && LightOf(color) < 0.9f * LightOf(above))
            {
                return (float)row / Height;
            }
        }

        throw new InvalidOperationException("No wall in the picture.");
    }

    private static float Brightest(uint[] pixels)
    {
        float most = 0;
        for (int index = (Height * 2 / 3) * Width; index < pixels.Length; index++)
        {
            most = Math.Max(most, LightOf(ColorOf(pixels[index])));
        }

        return most;
    }
}
