using System.Numerics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Scene;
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
    public void AFrameOfWaterAllocatesNothing()
    {
        AddFloor(-1, White);
        _builder.AddLake(0, 20, 2, Lake);
        _builder.Render();
        _builder.Render();

        _builder.MeasureRender().Should().Be(0);
    }

    private void AddFloor(float height, Vector3 color)
    {
        _builder.AddBox(new Vector3(-150, height - 1, -150), new Vector3(150, height, 150), color);
    }
}
