using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Scene;
using static Straylight.Engine.Graphics.Tests.Rendering.Water.WaterPassTestsBuilder;

namespace Straylight.Engine.Graphics.Tests.Rendering.Water;

public sealed class UnderwaterTests : IDisposable
{
    private static readonly Vector3 White = new Vector3(0.9f);

    private readonly WaterPassTestsBuilder _builder = new WaterPassTestsBuilder();
    public UnderwaterTests()
    {
        _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSkyShowsOverheadAndTheDeepBelow(bool traced)
    {
        if (traced)
        {
            _builder.TraceRays();
        }

        _builder.AddLake(0, 20, 2, Lake);
        AddFloor(-4, White);
        _builder.LookFrom(new Vector3(0, -1, 6), -40);

        uint[] pixels = _builder.Render();

        // Up at 40 degrees through a 60 degree lens the window's rim, 41 degrees over the horizon, runs across the middle.
        float overhead = LightOf(ColorAt(pixels, 0.5f, 0.1f));
        float level = LightOf(ColorAt(pixels, 0.5f, 0.9f));
        overhead.Should().BeGreaterThan(1.5f * level);
    }

    [Fact]
    public void TheWaterTakesTheRedOfWhatIsFar()
    {
        AddFloor(-4, White);
        _builder.AddBox(new Vector3(-9, -4, 3), new Vector3(-0.1f, -0.2f, 3.2f), White);
        _builder.AddBox(new Vector3(0.1f, -4, -8), new Vector3(20, -0.2f, -7.8f), White);
        _builder.AddLake(0, 20, 2, Lake);
        _builder.LookFrom(new Vector3(0, -1.5f, 6), 0);

        uint[] pixels = _builder.Render();

        Vector3 near = ColorAt(pixels, 0.35f, 0.5f);
        Vector3 far = ColorAt(pixels, 0.6f, 0.5f);
        (far.X / far.Z).Should().BeLessThan(0.6f * near.X / near.Z);
    }

    [Fact]
    public void TheSurfaceCrossesALensThatIsHalfUnder()
    {
        AddFloor(-4, White);
        _builder.LookFrom(new Vector3(0, 0, 6), 0);
        uint[] dry = _builder.Render();
        _builder.AddLake(0, 20, 2, Lake);

        uint[] pixels = _builder.Render();

        ColorAt(pixels, 0.5f, 0.2f).Should().Be(ColorAt(dry, 0.5f, 0.2f));
        Vector3 under = ColorAt(pixels, 0.5f, 0.85f);
        under.X.Should().BeLessThan(0.6f * under.Z);
        // A dark edge no thicker than a few pixels parts them.
        float edge = LightOf(ColorAt(pixels, 0.5f, 0.5f, 0));
        edge.Should().BeLessThan(0.8f * LightOf(ColorAt(dry, 0.5f, 0.5f, 0)));
        ColorAt(pixels, 0.5f, 0.47f, 0).Should().Be(ColorAt(dry, 0.5f, 0.47f, 0));
    }

    [Fact]
    public void TheAirsHazeStopsAtTheWater()
    {
        _builder.AddLake(0, 20, 2, Lake);
        _builder.LookFrom(new Vector3(0, -2, 6), 20);
        uint[] clear = _builder.Render();
        _builder.Mood.HazeDensity = 1;
        _builder.Mood.HazeStart = 1;
        _builder.Mood.HazeMax = 1;
        _builder.Mood.HazeColor = new Vector3(1, 0, 0);

        uint[] hazy = _builder.Render();

        ColorAt(hazy, 0.5f, 0.6f).Should().Be(ColorAt(clear, 0.5f, 0.6f));
    }

    [Fact]
    public void ACellarBesideTheWaterStaysDry()
    {
        AddFloor(-4, White);
        _builder.AddBox(new Vector3(-3, -4, 0), new Vector3(3, 1, 0.2f), White);
        _builder.LookFrom(new Vector3(0, -2, 6), 0);
        uint[] dry = _builder.Render();
        int row = _builder.AddLake(0, 20, 2, Lake);
        _builder.Scene.Waters.Map[row] = _builder.AddMap(new Vector4(0, 0, 0, -1));
        _builder.Scene.Waters.MapPlace[row] = new Vector4(-20, -20, 1f / 40, 1f / 40);

        uint[] pixels = _builder.Render();

        ColorAt(pixels, 0.5f, 0.5f, 4).Should().Be(ColorAt(dry, 0.5f, 0.5f, 4));
    }

    [Fact]
    public void ACaveUnderTheBedStaysDry()
    {
        AddFloor(-9, White);
        _builder.AddBox(new Vector3(-3, -9, 0), new Vector3(3, -4, 0.2f), White);
        _builder.LookFrom(new Vector3(0, -7, 6), 0);
        uint[] dry = _builder.Render();
        int row = _builder.AddLake(0, 20, 2, Lake);
        _builder.Scene.Waters.Map[row] = _builder.AddMap(new Vector4(0, 0, 0, 3));
        _builder.Scene.Waters.MapPlace[row] = new Vector4(-20, -20, 1f / 40, 1f / 40);

        uint[] pixels = _builder.Render();

        ColorAt(pixels, 0.5f, 0.5f, 4).Should().Be(ColorAt(dry, 0.5f, 0.5f, 4));
    }

    [Fact]
    public void AnOrthographicViewHasNoEyeToDip()
    {
        AddFloor(-9, White);
        Quaternion down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 6);
        CameraSetup camera = CameraSetup.FromPose(CameraProjection.Orthographic(2, 0.1f, 60), new Vector3(0, -3, 0), down);
        _builder.Scene.CameraCount = 0;
        _builder.Scene.AddCamera(camera);
        Vector3 dry = ColorAt(_builder.Render(), 0.5f, 0.5f);
        _builder.AddLake(0, 20, 2, Lake);

        Vector3 seen = ColorAt(_builder.Render(), 0.5f, 0.5f);

        (seen.X / seen.Z).Should().BeApproximately(dry.X / dry.Z, 0.02f);
    }

    [Fact]
    public void AFrameUnderWaterAllocatesNothing()
    {
        _builder.AddLake(0, 20, 2, Lake);
        AddFloor(-4, White);
        _builder.LookFrom(new Vector3(0, -1, 6), 0);
        _builder.Render();

        _builder.MeasureRender().Should().Be(0);
    }

    private void AddFloor(float height, Vector3 color)
    {
        _builder.AddBox(new Vector3(-30, height - 0.5f, -30), new Vector3(30, height, 30), color);
    }
}
