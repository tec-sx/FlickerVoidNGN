using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererAntiAliasingTests : IDisposable
{
    private const int Size = RendererTestsBuilder.Size;

    /// <summary>The sRGB steps two neighbours differ by across an edge worth smoothing.</summary>
    private const int EdgeSteps = 24;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void Cmaa2LeavesAPictureWithoutEdgesExactlyAsItWas()
    {
        Renderer renderer = _builder.BuildSrgb();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero, 4);

        uint[] plain = _builder.Render();
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        uint[] smoothed = _builder.Render();

        renderer.Statistics.EdgesSmoothed.Should().BeTrue();
        smoothed.Should().Equal(plain, "a floor that fills the view has no edge, and a copy changes no byte");
    }

    [Fact]
    public void Cmaa2GivesASlantedEdgeStepsBetweenItsTwoSidesAndLeavesTheRestUntouched()
    {
        Renderer renderer = _builder.BuildSrgb();
        PlaceSlantedFloor();

        uint[] plain = _builder.Render();
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        uint[] smoothed = _builder.Render();

        int changed = 0;
        int far = 0;
        int outside = 0;
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                uint before = RendererTestsBuilder.Pixel(plain, x, y);
                uint after = RendererTestsBuilder.Pixel(smoothed, x, y);
                if (before == after)
                {
                    continue;
                }

                changed++;
                if (!IsNearAnEdge(plain, x, y, 2))
                {
                    far++;
                }

                if (!IsBetweenItsNeighbours(plain, x, y, RendererTestsBuilder.Red(after)))
                {
                    outside++;
                }
            }
        }

        changed.Should().BeGreaterThan(20, "the four slanted sides are staircases");
        far.Should().Be(0, "only pixels on an edge are touched");
        outside.Should().Be(0, "a smoothed pixel lies between what was around it");
    }

    [Fact]
    public void Cmaa2SmoothsAnEdgeBetweenTwoColoursOfOneBrightness()
    {
        Renderer renderer = _builder.BuildSrgb();
        MeshHandle paving = _builder.AddFloorMesh("Paving", new Vector4(0.3f, 0.3f, 0.3f, 1));
        MeshHandle[] roofs = new MeshHandle[30];
        int best = 0;
        float bestStep = 1;
        for (int candidate = 0; candidate < roofs.Length; candidate++)
        {
            float green = 0.015f * candidate;
            roofs[candidate] = _builder.AddFloorMesh("Roof " + candidate, new Vector4(0.9f, green, green, 1));
            uint[] tried = RenderRoofOnPaving(paving, roofs[candidate]);
            float step = MathF.Abs(LumaStep(tried));
            if (step < bestStep)
            {
                bestStep = step;
                best = candidate;
            }
        }

        uint[] plain = RenderRoofOnPaving(paving, roofs[best]);
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        uint[] smoothed = _builder.Render();

        int changed = 0;
        for (int index = 0; index < plain.Length; index++)
        {
            if (plain[index] != smoothed[index])
            {
                changed++;
            }
        }

        bestStep.Should().BeLessThan(0.02f, "the red roof is as bright as the grey paving, so luma sees no edge between them");
        ColourStep(plain).Should().BeGreaterThan(0.07f, "their colours are further apart than the threshold");
        changed.Should().BeGreaterThan(20, "edges are judged by colour, and the roof's four slanted sides are staircases");
    }

    [Fact]
    public void Cmaa2GivesTheSamePictureEveryTime()
    {
        Renderer renderer = _builder.BuildSrgb();
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        PlaceSlantedFloor();

        uint[] first = _builder.Render();
        uint[] second = _builder.Render();

        second.Should().Equal(first, "the blends are gathered before they are applied, whatever thread found them first");
    }

    [Fact]
    public void Cmaa2HoldsMemoryOnlyWhileItIsChosen()
    {
        Renderer renderer = _builder.Build();
        PlaceSlantedFloor();

        _builder.Render();
        long off = renderer.SmoothingMemory;
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        _builder.Render();
        long on = renderer.SmoothingMemory;
        renderer.AntiAliasing = AntiAliasing.Off;
        _builder.Render();

        off.Should().Be(0);
        on.Should().BeGreaterThan(Size * Size * 4);
        renderer.SmoothingMemory.Should().Be(0, "leaving the choice gives the picture and the lists back");
    }

    [Fact]
    public void AFrameSmoothedByCmaa2AllocatesNothing()
    {
        Renderer renderer = _builder.Build();
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        PlaceSlantedFloor();
        _builder.Render();

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    [Fact]
    public void ADlssChoiceWithoutDlssSmoothsWithCmaa2()
    {
        Renderer renderer = _builder.Build();
        renderer.AntiAliasing = AntiAliasing.DlssQuality;
        PlaceSlantedFloor();

        _builder.Render();

        renderer.Statistics.Upscaled.Should().BeFalse("the software GPU has no DLSS");
        renderer.Statistics.EdgesSmoothed.Should().BeTrue("so no GPU is left without anti-aliasing by the default");
    }

    [Fact]
    public void ASampleShiftMovesThePictureByThatManyPixelsRightAndDown()
    {
        Renderer renderer = _builder.BuildSrgb();
        PlaceSlantedFloor();

        uint[] plain = _builder.Render();
        renderer.SampleShift = new Vector2(1, 2);
        uint[] moved = _builder.Render();
        renderer.SampleShift = new Vector2(0.5f, 0);
        uint[] between = _builder.Render();

        int wrong = 0;
        for (int y = 4; y < Size - 4; y++)
        {
            for (int x = 4; x < Size - 4; x++)
            {
                int was = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(plain, x - 1, y - 2));
                int now = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(moved, x, y));
                if (Math.Abs(was - now) > 2)
                {
                    wrong++;
                }
            }
        }

        wrong.Should().Be(0, "an orthographic view steps in whole pixels by itself, and the shift moves its picture within them");
        between.Should().NotEqual(plain, "half a pixel puts other samples on the slanted edges");
    }

    private void PlaceSlantedFloor()
    {
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        Matrix4x4 world = Matrix4x4.CreateRotationY(0.2f);
        _builder.Place(floor, 1, in world);
    }

    private uint[] RenderRoofOnPaving(MeshHandle paving, MeshHandle roof)
    {
        _builder.Scene.Meshes.Clear();
        _builder.Place(paving, 1, new Vector3(0, -0.01f, 0), 4);
        Matrix4x4 world = Matrix4x4.CreateRotationY(0.2f);
        _builder.Place(roof, 2, in world);
        return _builder.Render();
    }

    /// <summary>The roof's luma less the paving's, as Cmaa2.hlsl would take it: of the square roots of the linear colour.</summary>
    private static float LumaStep(uint[] pixels)
    {
        Vector3 weights = new Vector3(0.299f, 0.587f, 0.114f);
        Vector3 roof = EdgeColor(RendererTestsBuilder.Pixel(pixels, Size / 2, Size / 2));
        Vector3 paving = EdgeColor(RendererTestsBuilder.Pixel(pixels, 2, 2));
        return Vector3.Dot(roof, weights) - Vector3.Dot(paving, weights);
    }

    /// <summary>The distance Cmaa2.hlsl judges the edge between roof and paving by: each channel's difference by its weight.</summary>
    private static float ColourStep(uint[] pixels)
    {
        Vector3 weights = new Vector3(0.299f, 0.587f, 0.114f);
        Vector3 roof = EdgeColor(RendererTestsBuilder.Pixel(pixels, Size / 2, Size / 2));
        Vector3 paving = EdgeColor(RendererTestsBuilder.Pixel(pixels, 2, 2));
        return Vector3.Dot(Vector3.Abs(roof - paving), weights);
    }

    private static Vector3 EdgeColor(uint pixel)
    {
        float red = MathF.Sqrt(ToLinear(RendererTestsBuilder.Red(pixel)));
        float green = MathF.Sqrt(ToLinear(RendererTestsBuilder.Green(pixel)));
        float blue = MathF.Sqrt(ToLinear(RendererTestsBuilder.Blue(pixel)));
        return new Vector3(red, green, blue);
    }

    private static float ToLinear(int steps)
    {
        float value = steps / 255f;
        if (value <= 0.04045f)
        {
            return value / 12.92f;
        }

        return MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
    }

    private static bool IsNearAnEdge(uint[] pixels, int x, int y, int reach)
    {
        for (int row = Math.Max(y - reach, 0); row <= Math.Min(y + reach, Size - 1); row++)
        {
            for (int column = Math.Max(x - reach, 0); column <= Math.Min(x + reach, Size - 1); column++)
            {
                int here = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column, row));
                if (column + 1 < Size)
                {
                    int right = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column + 1, row));
                    if (Math.Abs(here - right) > EdgeSteps)
                    {
                        return true;
                    }
                }

                if (row + 1 < Size)
                {
                    int below = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column, row + 1));
                    if (Math.Abs(here - below) > EdgeSteps)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool IsBetweenItsNeighbours(uint[] pixels, int x, int y, int red)
    {
        int least = 255;
        int most = 0;
        for (int row = Math.Max(y - 1, 0); row <= Math.Min(y + 1, Size - 1); row++)
        {
            for (int column = Math.Max(x - 1, 0); column <= Math.Min(x + 1, Size - 1); column++)
            {
                int here = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, column, row));
                least = Math.Min(least, here);
                most = Math.Max(most, here);
            }
        }

        return red >= least - 1 && red <= most + 1;
    }
}
