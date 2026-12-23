using System.Numerics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Scene;
using static Straylight.Engine.Graphics.Tests.Rendering.Water.WaterPassTestsBuilder;

namespace Straylight.Engine.Graphics.Tests.Rendering.Water;

/// <summary>What touches the water leaves on it, and what the water leaves on its bed and its banks.</summary>
public sealed class WaterSimulationTests : IDisposable
{
    private static readonly Vector3 White = new Vector3(0.9f);

    private readonly WaterPassTestsBuilder _builder = new WaterPassTestsBuilder();
    private readonly Renderer _renderer;

    public WaterSimulationTests()
    {
        _renderer = _builder.Build();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AStoneThatFallsInLeavesARingThatWidensAndDies()
    {
        AddFloor(-3, 0, 0);
        _builder.AddLake(0, 20, 2, Clear);
        _renderer.DebugView = DebugView.Normal;
        uint[] still = _builder.Render();
        ThrowStone(new Vector3(0, 0, 0));

        uint[] early = Run(0.4f);
        uint[] later = Run(1.6f);
        uint[] last = Run(12);

        // Two units from the middle, and in it.
        Tilt(early, still, 0.5f + (2 / 16f)).Should().BeLessThan(0.003f);
        Tilt(early, still, 0.5f + (0.6f / 16f)).Should().BeGreaterThan(0.02f);
        Tilt(later, still, 0.5f + (2 / 16f)).Should().BeGreaterThan(0.005f);
        Tilt(last, still, 0.5f + (2 / 16f)).Should().BeLessThan(0.002f);
    }

    [Fact]
    public void ATouchOfASingleFrameOnRestingWaterRings()
    {
        AddFloor(-3, 0, 0);
        _builder.AddLake(0, 20, 2, Clear);
        _renderer.DebugView = DebugView.Normal;
        uint[] still = _builder.Render();
        _builder.Scene.Touches.Add(Vector3.Zero, 0.4f, new Vector3(0, -18, 0));
        Run(1 / 30f);
        _builder.Scene.Touches.Clear();

        uint[] ring = Run(0.4f);

        Tilt(ring, still, 0.5f + (0.6f / 16f)).Should().BeGreaterThan(0.02f);
    }

    [Fact]
    public void ARingDoesNotCrossABank()
    {
        AddFloor(-3, 0, 0);
        int left = _builder.AddLake(0, 20, 2, Clear);
        _builder.Scene.Waters.Map[left] = _builder.AddMap(new Vector4(0, 0, 0, 2), new Vector4(0, 0, 0, -0.1f), new Vector4(0, 0, 0, 2));
        // Three parts: water left of -1, a bank to 1, and water right of it.
        _builder.Scene.Waters.MapPlace[left] = new Vector4(-3, -1, 1 / 6f, 1);
        _renderer.DebugView = DebugView.Normal;
        uint[] still = _builder.Render();
        ThrowStone(new Vector3(-2.5f, 0, 0));

        uint[] later = Run(2.5f);

        Tilt(later, still, 0.5f - (4.5f / 16f)).Should().BeGreaterThan(0.002f);
        Tilt(later, still, 0.5f + (2.5f / 16f)).Should().BeLessThan(0.0005f);
    }

    [Fact]
    public void RipplesRestWhileTheTimeDoes()
    {
        AddFloor(-3, 0, 0);
        _builder.AddLake(0, 20, 2, Clear);
        _renderer.DebugView = DebugView.Normal;
        ThrowStone(Vector3.Zero);
        uint[] now = Run(0.4f);

        _builder.Render().Should().Equal(now);
        _builder.Render().Should().Equal(now);
        Run(0.1f).Should().NotEqual(now);
    }

    [Fact]
    public void AWaderLeavesAWakeBehindIt()
    {
        AddFloor(-3, 0, 0);
        _builder.AddLake(0, 20, 2, Clear);
        _renderer.DebugView = DebugView.Normal;
        uint[] still = _builder.Render();
        Vector3 velocity = new Vector3(2, 0, 0);
        uint[] wake = still;
        for (int frame = 0; frame <= 60; frame++)
        {
            _builder.Scene.Touches.Clear();
            _builder.Scene.Touches.Add(new Vector3(-2, 0, 0) + (velocity * frame / 30f), 0.4f, velocity);
            _builder.Scene.Time = 1 + (frame / 30.0);
            wake = _builder.Render();
        }

        // It stands at 2; what it left lies behind it on both sides, and before it the water is still.
        SpreadBetween(wake, still, 0.45f, 0.6f).Should().BeGreaterThan(0.01f);
        SpreadBetween(wake, still, 0.75f, 0.95f).Should().BeLessThan(0.002f);
    }

    [Fact]
    public void ATouchWithANumberThatIsNoneIsLeftOut()
    {
        AddFloor(-3, 0, 0);
        _builder.AddLake(0, 20, 2, Clear);
        _builder.Render();
        _builder.Scene.Touches.Add(new Vector3(float.NaN), 1, Vector3.One);
        _builder.Scene.Time = 0.05;

        _builder.Render();

        _renderer.Context.Odd.Touches.Should().Be(1);
    }

    [Fact]
    public void TheSunDrawsANetOnTheBedAndNoneWhereItDoesNotShine()
    {
        AddFloor(-1, 0, 0);
        int row = _builder.AddLake(0, 20, 2, Clear);
        uint[] plain = _builder.Render();
        WaterLookValues look = Clear;
        look.Caustics = 1;
        _builder.Scene.Waters.Look[row] = look;

        uint[] netted = _builder.Render();

        SpreadOf(netted, 0.2f, 0.2f, 0.8f, 0.8f).Should().BeGreaterThan(SpreadOf(plain, 0.2f, 0.2f, 0.8f, 0.8f) + 0.02f);
        float whole = LightOf(ColorAt(netted, 0.5f, 0.5f, 60));
        whole.Should().BeInRange(0.85f * LightOf(ColorAt(plain, 0.5f, 0.5f, 60)), 1.15f * LightOf(ColorAt(plain, 0.5f, 0.5f, 60)));
        _builder.Mood.SunIntensity = 0;
        SpreadOf(_builder.Render(), 0.2f, 0.2f, 0.8f, 0.8f).Should().BeLessThan(0.01f);
    }

    [Fact]
    public void TheBankIsWetJustOverTheWater()
    {
        WaterLookValues look = Clear;
        look.WetHeight = 0.4f;
        AddFloor(0.1f, -8, 0);
        AddFloor(1.5f, 0, 8);
        uint[] dry = _builder.Render();
        _builder.AddLake(0, 20, 2, look);

        uint[] wet = _builder.Render();

        LightOf(ColorAt(wet, 0.25f, 0.5f)).Should().BeLessThan(0.85f * LightOf(ColorAt(dry, 0.25f, 0.5f)));
        ColorAt(wet, 0.75f, 0.5f).Should().Be(ColorAt(dry, 0.75f, 0.5f));
    }

    private static float Tilt(uint[] pixels, uint[] still, float x)
    {
        return SpreadBetween(pixels, still, x - 0.03f, x + 0.03f);
    }

    // How far a column of the picture round its middle differs from the still water's, on the whole.
    private static float SpreadBetween(uint[] pixels, uint[] still, float left, float right)
    {
        float sum = 0;
        int count = 0;
        for (int y = Height * 3 / 8; y < Height * 5 / 8; y++)
        {
            for (int x = (int)(left * Width); x < (int)(right * Width); x++)
            {
                int index = (y * Width) + x;
                sum += Vector3.Distance(ColorOf(pixels[index]), ColorOf(still[index]));
                count++;
            }
        }

        return sum / count;
    }

    private void ThrowStone(Vector3 place)
    {
        _builder.Scene.Touches.Add(place, 0.4f, new Vector3(0, -6, 0));
        for (int frame = 0; frame < 3; frame++)
        {
            _builder.Scene.Time += 1 / 30.0;
            _builder.Render();
        }

        _builder.Scene.Touches.Clear();
    }

    private uint[] Run(float seconds)
    {
        uint[] pixels = Array.Empty<uint>();
        int frames = (int)MathF.Round(seconds * 30);
        for (int frame = 0; frame < frames; frame++)
        {
            _builder.Scene.Time += 1 / 30.0;
            pixels = _builder.Render();
        }

        return pixels;
    }

    private void AddFloor(float height, float left, float right)
    {
        if (left == right)
        {
            left = -30;
            right = 30;
        }

        _builder.AddBox(new Vector3(left, height - 1, -30), new Vector3(right, height, 30), White);
    }
}
