using System.Numerics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Textures;
using static Straylight.Engine.Graphics.Tests.Rendering.Water.WaterPassTestsBuilder;

namespace Straylight.Engine.Graphics.Tests.Rendering.Water;

public sealed class WaterPassTests : IDisposable
{
    private static readonly Vector3 White = new Vector3(0.9f);
    private static readonly Vector3 Red = new Vector3(0.8f, 0.05f, 0.05f);

    private readonly WaterPassTestsBuilder _builder = new WaterPassTestsBuilder();
    private readonly Renderer _renderer;

    public WaterPassTests()
    {
        _renderer = _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASceneWithoutWaterHoldsNothingForIt()
    {
        AddFloor(-1, White);
        uint[] dry = _builder.Render();
        _renderer.WaterPass.Holds.Should().BeFalse();
        int row = _builder.AddLake(0, 20, 2, Lake);
        _builder.Render().Should().NotEqual(dry);
        _renderer.WaterPass.Holds.Should().BeTrue();

        _builder.Scene.Waters.Remove(row);

        _builder.Render().Should().Equal(dry);
        _renderer.WaterPass.Holds.Should().BeFalse();
    }

    [Fact]
    public void WaterSwitchedOffIsNotDrawn()
    {
        AddFloor(-1, White);
        uint[] dry = _builder.Render();
        _builder.AddLake(0, 20, 2, Lake);
        _renderer.Water = false;

        _builder.Render().Should().Equal(dry);
        _renderer.WaterPass.Holds.Should().BeFalse();
    }

    [Fact]
    public void TheBedShowsThroughShallowWaterAndTurnsBlueWithDepth()
    {
        AddFloor(-0.05f, Red);
        _builder.AddLake(0, 20, 2, Lake);
        Vector3 shallow = ColorAt(_builder.Render(), 0.5f, 0.5f);

        _builder.Scene.Meshes.Clear();
        AddFloor(-3, Red);
        Vector3 deep = ColorAt(_builder.Render(), 0.5f, 0.5f);

        shallow.X.Should().BeGreaterThan(3 * shallow.Z);
        deep.X.Should().BeLessThan(0.6f * shallow.X);
        deep.Z.Should().BeGreaterThan(shallow.Z);
    }

    [Fact]
    public void MurkHidesTheBed()
    {
        WaterLookValues look = Clear;
        look.Murk = 3;
        look.Scatter = new Vector3(0.02f, 0.2f, 0.05f);
        _builder.AddLake(0, 20, 2, look);
        AddFloor(-3, White);
        Vector3 overWhite = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _builder.Scene.Meshes.Clear();
        AddFloor(-3, Red);

        Vector3 overRed = ColorAt(_builder.Render(), 0.5f, 0.5f);

        Vector3.Distance(overWhite, overRed).Should().BeLessThan(0.01f);
        overWhite.Y.Should().BeGreaterThan(2 * overWhite.X);
    }

    [Fact]
    public void SeenFlatItMirrorsTheSkyAndSeenFromAboveItShowsTheBed()
    {
        _builder.Mood.SkyZenith = new Vector3(0, 0, 0.8f);
        _builder.Mood.SkyHorizon = new Vector3(0, 0, 0.8f);
        AddFloor(-0.5f, Red);
        _builder.AddLake(0, 150, 10, Clear);
        Vector3 above = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _builder.LookFrom(new Vector3(0, 1, 60), 0);

        Vector3 flat = ColorAt(_builder.Render(), 0.5f, 0.52f);

        above.X.Should().BeGreaterThan(2 * above.Z);
        flat.Z.Should().BeGreaterThan(2 * flat.X);
    }

    [Fact]
    public void ClearShallowWaterIsAThinGlazeOverItsBed()
    {
        AddFloor(-0.05f, White);
        float dry = LightOf(ColorAt(_builder.Render(), 0.5f, 0.5f));
        _builder.AddLake(0, 20, 2, Lake);

        float shallow = LightOf(ColorAt(_builder.Render(), 0.5f, 0.5f));

        shallow.Should().BeInRange(0.8f * dry, dry);
    }

    [Fact]
    public void TheDepthAndTheMotionAreTheWaters()
    {
        AddFloor(-5, White);
        _renderer.DebugView = DebugView.Depth;
        Vector3 floor = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _builder.AddLake(0, 20, 2, Lake);
        Vector3 water = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _renderer.DebugView = DebugView.Motion;
        _builder.Render();

        Vector3 still = ColorAt(_builder.Render(), 0.5f, 0.5f);

        water.X.Should().NotBeApproximately(floor.X, 0.02f);
        Vector3.Distance(still, ColorAt(_builder.Render(), 0.2f, 0.8f)).Should().BeLessThan(0.01f);
    }

    [Fact]
    public void WhatStandsBeforeTheWaterHidesIt()
    {
        AddFloor(-1, White);
        _builder.AddBox(new Vector3(-20, 1, -20), new Vector3(0, 1.5f, 20), Red);
        uint[] dry = _builder.Render();
        _builder.AddLake(0, 20, 2, Lake);

        uint[] wet = _builder.Render();

        ColorAt(wet, 0.25f, 0.5f).Should().Be(ColorAt(dry, 0.25f, 0.5f));
        ColorAt(wet, 0.75f, 0.5f).Should().NotBe(ColorAt(dry, 0.75f, 0.5f));
    }

    [Fact]
    public void GlassOverTheWaterShowsTheWaterBehindIt()
    {
        AddFloor(-3, Red);
        _builder.AddGlass(new Vector3(-2, 1, -2), new Vector3(2, 1.1f, 2));
        Vector3 dry = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _builder.AddLake(0, 20, 2, Lake);

        Vector3 wet = ColorAt(_builder.Render(), 0.5f, 0.5f);

        wet.X.Should().BeLessThan(0.7f * dry.X);
        (wet.Z / wet.X).Should().BeGreaterThan(1.5f * dry.Z / dry.X);
    }

    [Fact]
    public void ASurfaceWithANumberThatIsNoneIsLeftOut()
    {
        AddFloor(-1, White);
        uint[] dry = _builder.Render();
        int row = _builder.AddLake(0, 20, 2, Lake);
        _builder.Scene.Waters.Level[row] = float.NaN;

        _builder.Render().Should().Equal(dry);

        _renderer.Context.Odd.Waters.Should().Be(1);
    }

    [Fact]
    public void WavesLiftTheSurfaceAsTheScenesTimeRuns()
    {
        AddFloor(-5, White);
        int row = _builder.AddLake(0, 20, 0.5f, Lake);
        _builder.Scene.Waters.Waves[row] = OneWave(9, 1, MathF.PI / 2);
        _renderer.DebugView = DebugView.Depth;
        Vector3 crest = ColorAt(_builder.Render(), 0.5f, 0.5f);
        Vector3 again = ColorAt(_builder.Render(), 0.5f, 0.5f);

        _builder.Scene.Time = 2;

        Vector3 trough = ColorAt(_builder.Render(), 0.5f, 0.5f);
        again.Should().Be(crest);
        Vector3.Distance(trough, crest).Should().BeGreaterThan(0.01f);
    }

    [Fact]
    public void WavesDieTowardTheShore()
    {
        AddFloor(-5, White);
        int row = _builder.AddLake(0, 20, 0.5f, Lake);
        uint[] still = _builder.Render();
        _builder.Scene.Waters.Waves[row] = OneWave(9, 1, MathF.PI / 2);
        _builder.Scene.Waters.Map[row] = _builder.AddMap(Vector4.Zero);

        _builder.Render().Should().Equal(still);
    }

    [Fact]
    public void PaintedRipplesTiltTheWaterAndRestWithTheTime()
    {
        WaterLookValues look = Clear;
        AddFloor(-1, Red);
        int row = _builder.AddLake(0, 20, 2, look);
        _renderer.DebugView = DebugView.Normal;
        float smooth = SpreadOf(_builder.Render(), 0.2f, 0.2f, 0.8f, 0.8f);
        look.DetailStrength = 1;
        _builder.Scene.Waters.Look[row] = look;

        uint[] ruffled = _builder.Render();

        SpreadOf(ruffled, 0.2f, 0.2f, 0.8f, 0.8f).Should().BeGreaterThan(smooth + 0.005f);
        _builder.Render().Should().Equal(ruffled);
        _builder.Scene.Time = 0.7;
        _builder.Render().Should().NotEqual(ruffled);
    }

    [Fact]
    public void FoamLiesWhereTheWaterIsShallow()
    {
        WaterLookValues look = Clear;
        look.FoamShore = 1;
        AddFloor(-4, Red);
        _builder.AddBox(new Vector3(-20, -4, -20), new Vector3(0, -0.05f, 20), Red);
        int row = _builder.AddLake(0, 20, 2, look);
        _builder.Scene.Waters.Map[row] = _builder.AddMap(new Vector4(0, 0, 0, 4));

        uint[] pixels = _builder.Render();

        // Only foam is anything but red here.
        LargestGreen(pixels, 0, 0.45f).Should().BeGreaterThan(0.4f);
        LargestGreen(pixels, 0.55f, 1).Should().BeLessThan(0.3f);
    }

    [Fact]
    public void ARiversMapLaysFoamAndAFoldedCrestBreaks()
    {
        WaterLookValues look = Clear;
        look.FoamFlow = 1;
        look.FoamCrest = 1;
        AddFloor(-4, Red);
        int row = _builder.AddLake(0, 20, 0.5f, look);
        LargestGreen(_builder.Render(), 0, 1).Should().BeLessThan(0.3f);
        _builder.Scene.Waters.Map[row] = _builder.AddMap(new Vector4(0, 0, 1, 4));
        LargestGreen(_builder.Render(), 0, 1).Should().BeGreaterThan(0.4f);

        _builder.Scene.Waters.Map[row] = TextureHandle.None;
        _builder.Scene.Waters.Waves[row] = OneWave(6, 0.8f, 1);

        LargestGreen(_builder.Render(), 0, 1).Should().BeGreaterThan(0.4f);
    }

    [Fact]
    public void ALampStandsInTheWaterAsAHighlight()
    {
        _builder.Mood.Ambient = 0;
        _builder.Mood.SunIntensity = 0;
        _builder.Mood.SkyZenith = Vector3.Zero;
        _builder.Mood.SkyHorizon = Vector3.Zero;
        _builder.AddLake(0, 20, 2, Clear);
        float dark = LightOf(ColorAt(_builder.Render(), 0.5f, 0.5f));
        PointLight lamp = PointLight.Default();
        lamp.Intensity = 20;
        lamp.Range = 12;
        _builder.Scene.PointLights.Add(new Vector3(0, 3, 0), lamp);

        uint[] lit = _builder.Render();

        LightOf(ColorAt(lit, 0.5f, 0.5f)).Should().BeGreaterThan(dark + 0.1f);
        LightOf(ColorAt(lit, 0.1f, 0.5f)).Should().BeLessThan(dark + 0.03f);
    }

    [Fact]
    public void RainRingsTheWaterUnderTheOpenSkyOnly()
    {
        AddFloor(-1, Red);
        _builder.AddLake(0, 20, 2, Clear);
        _builder.LookFrom(new Vector3(0, 1, 0), 80);
        _renderer.DebugView = DebugView.Normal;
        uint[] dry = _builder.Render();
        _builder.Mood.Rain = 1;
        SpreadOf(_builder.Render(), 0.2f, 0.2f, 0.8f, 0.8f).Should().BeGreaterThan(0.002f);

        _builder.Scene.Indoors.Add(new Vector3(-20, -5, -20), new Vector3(20, 5, 20), 1, 0);

        _builder.Render().Should().Equal(dry);
    }

    [Fact]
    public void AFrameOfWaterAllocatesNothing()
    {
        AddFloor(-1, White);
        _builder.AddLake(0, 20, 2, Lake);
        _builder.Render();
        _builder.Render();

        _builder.MeasureRender().Should().Be(0);
    }

    private static float LargestGreen(uint[] pixels, float left, float right)
    {
        float largest = 0;
        for (int index = 0; index < pixels.Length; index++)
        {
            float x = (index % Width) / (float)Width;
            if (x >= left && x < right)
            {
                largest = MathF.Max(largest, ColorOf(pixels[index]).Y);
            }
        }

        return largest;
    }

    private void AddFloor(float height, Vector3 color)
    {
        _builder.AddBox(new Vector3(-150, height - 1, -150), new Vector3(150, height, 150), color);
    }
}
