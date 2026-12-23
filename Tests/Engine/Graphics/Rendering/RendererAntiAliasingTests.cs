using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering;

public sealed class RendererAntiAliasingTests : IDisposable
{
    private const int Size = RendererTestsBuilder.Size;

    /// <summary>The sRGB steps two neighbours differ by across an edge worth smoothing.</summary>
    private const int EdgeSteps = 24;

    /// <summary>The mean sRGB steps off the reference on the rails' edges that CMAA2 stays above and MSAA 4x below.</summary>
    private const double RailBound = 14;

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

    [Theory]
    [InlineData(AntiAliasing.Cmaa2)]
    [InlineData(AntiAliasing.Msaa4x)]
    public void AnOutlineIsSmoothedWithThePicture(AntiAliasing choice)
    {
        Renderer renderer = _builder.BuildSrgb();
        MeshHandle floor = _builder.AddFloorMesh("Floor", new Vector4(0, 0, 0, 1));
        Matrix4x4 world = Matrix4x4.CreateRotationY(0.2f);
        int row = _builder.Place(floor, 1, in world);
        _builder.Scene.Meshes.Outline[row] = new Vector4(1, 0, 0, 1);

        uint[] plain = _builder.Render();
        renderer.AntiAliasing = choice;
        uint[] smoothed = _builder.Render();

        int changed = 0;
        for (int index = 0; index < plain.Length; index++)
        {
            if (RendererTestsBuilder.Red(plain[index]) != RendererTestsBuilder.Red(smoothed[index]))
            {
                changed++;
            }
        }

        changed.Should().BeGreaterThan(20, "a black floor on black has no red but the line's, and the red line's slanted sides are staircases in the picture that is smoothed");
    }

    [Fact]
    public void Msaa4xLeavesAPictureWithoutEdgesExactlyAsItWas()
    {
        Renderer renderer = _builder.BuildSrgb();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        Matrix4x4 tilted = Matrix4x4.CreateScale(4) * Matrix4x4.CreateRotationX(0.5f);
        _builder.Place(floor, 1, in tilted);

        uint[] plain = _builder.Render();
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        uint[] smoothed = _builder.Render();

        renderer.Statistics.Covered.Should().BeTrue();
        smoothed.Should().Equal(plain, "a pixel whose four samples lie on its own surface is copied, however the surface slants");
    }

    [Fact]
    public void Msaa4xComesNearerToSixtyFourSamplesOnThinRailsThanCmaa2Can()
    {
        Renderer renderer = _builder.BuildSrgb();
        PlaceRails();
        uint[] plain = _builder.Render();
        uint[] reference = RenderReference(renderer);
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        uint[] cmaa2 = _builder.Render();
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        uint[] msaa = _builder.Render();

        double off = EdgeError(reference, plain, plain);
        double byShape = EdgeError(reference, plain, cmaa2);
        double byCoverage = EdgeError(reference, plain, msaa);

        off.Should().BeGreaterThan(RailBound, "rails about a pixel wide are dashes with one sample");
        byShape.Should().BeGreaterThan(RailBound, "CMAA2 has only the dashes to work from");
        byCoverage.Should().BeLessThan(RailBound, "four samples a pixel see the rail between the pixels' centres");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Msaa4xSeesAPosedSkinWhereItsPosePutsIt(bool instanced)
    {
        Renderer renderer = _builder.BuildSrgb();
        PlaceSkinnedRails(instanced);
        uint[] plain = _builder.Render();
        uint[] reference = RenderReference(renderer);
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        uint[] msaa = _builder.Render();

        double off = EdgeError(reference, plain, plain);
        double byCoverage = EdgeError(reference, plain, msaa);

        off.Should().BeGreaterThan(RailBound, "posed rails about a pixel wide are dashes with one sample");
        byCoverage.Should().BeLessThan(RailBound, "the four samples see each rail where its joint moved it, eight pixels from where it was bound");
    }

    [Fact]
    public void APictureTakenUnderMsaa4xIsTheOneDrawn()
    {
        Renderer renderer = _builder.Build();
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        MeshHandle floor = _builder.AddFloorMesh("Floor", new Vector4(0.1f, 0.8f, 0.2f, 1));
        _builder.Place(floor, 1, Vector3.Zero);
        uint[] drawn = _builder.Render();

        SmallPicture picture = renderer.TakePicture(16)!;

        uint middle = RendererTestsBuilder.Pixel(drawn, 34, 34);
        int at = ((8 * 16) + 8) * 3;
        ((int)picture.Pixels[at + 1]).Should().BeCloseTo(RendererTestsBuilder.Green(middle), 2, "the small picture is graded from the resolved one");
        picture.Pixels[at + 1].Should().BeGreaterThan(40);
        picture.Pixels[1].Should().BeLessThan(picture.Pixels[at + 1], "the floor leaves the corners empty");
    }

    [Fact]
    public void Msaa4xHoldsMemoryOnlyWhileItIsChosen()
    {
        Renderer renderer = _builder.Build();
        PlaceSlantedFloor();

        _builder.Render();
        long off = renderer.CoverageMemory;
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        _builder.Render();
        long on = renderer.CoverageMemory;
        renderer.AntiAliasing = AntiAliasing.Cmaa2;
        _builder.Render();

        off.Should().Be(0);
        on.Should().Be(Size * Size * 24, "four samples of depth and the picture resolved into");
        renderer.CoverageMemory.Should().Be(0, "leaving the choice gives the samples back");
    }

    [Fact]
    public void AFrameWithMsaa4xAllocatesNothing()
    {
        Renderer renderer = _builder.Build();
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        PlaceRails();
        _builder.Render();

        long allocated = _builder.MeasureRender();

        allocated.Should().Be(0);
    }

    [Fact]
    public void Msaa4xOnAGpuWithoutFourSamplesSmoothsWithCmaa2AndSaysSoOnce()
    {
        Renderer renderer = _builder.WithoutFourSamples().Build();
        renderer.AntiAliasing = AntiAliasing.Msaa4x;
        PlaceSlantedFloor();

        _builder.Render();
        _builder.Render();

        renderer.Statistics.Covered.Should().BeFalse();
        renderer.Statistics.EdgesSmoothed.Should().BeTrue();
        renderer.CoverageMemory.Should().Be(0);
        _builder.CountLogged(LogLevel.Warning, "MSAA 4x is drawn as CMAA 2").Should().Be(1);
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

    /// <summary>White rails a pixel and a third wide at five slants, a unit over dark paving.</summary>
    private void PlaceRails()
    {
        MeshHandle paving = _builder.AddFloorMesh("Paving", new Vector4(0.05f, 0.05f, 0.05f, 1));
        MeshHandle rail = _builder.AddFloorMesh("Rail", false);
        _builder.Place(paving, 1, new Vector3(0, -1, 0), 4);
        for (int index = 0; index < 5; index++)
        {
            Matrix4x4 world = Matrix4x4.CreateScale(1.6f, 1, 0.042f) * Matrix4x4.CreateRotationY(0.11f + (0.37f * index)) * Matrix4x4.CreateTranslation(0.03f * index, 0.1f * index, (0.6f * index) - 1.2f);
            _builder.Place(rail, 2 + index, in world);
        }
    }

    /// <summary>The rails once more as skins on one joint, each bound half a unit beside its place and moved there by the pose.</summary>
    private void PlaceSkinnedRails(bool instanced)
    {
        const float Beside = 12;
        MeshHandle paving = _builder.AddFloorMesh("Paving", new Vector4(0.05f, 0.05f, 0.05f, 1));
        _builder.Place(paving, 1, new Vector3(0, -1, 0), 4);
        ModelFileWriter model = new ModelFileWriter();
        ModelFileWriter.Part part = RendererTestsBuilder.AddFloor(model);
        part.Skin = new byte[4 * 12];
        for (int vertex = 0; vertex < 4; vertex++)
        {
            part.Skin[(vertex * 12) + 8] = 255;
        }

        MeshHandle rail = _builder.LoadModel("SkinnedRail", model);
        SkinPalette skins = _builder.Scene.Skins;
        skins.Begin();
        int pose = skins.Reserve(1, false, true, 0);
        Span<Vector4> joints = skins.GetJoints(pose);
        joints[0] = new Vector4(0, 0, 0, 1);
        joints[1] = new Vector4(0, 0, Beside * 0.5f, 0);
        for (int index = 0; index < 5; index++)
        {
            Matrix4x4 world = Matrix4x4.CreateTranslation(0, 0, -Beside) * Matrix4x4.CreateScale(1.6f, 1, 0.042f) * Matrix4x4.CreateRotationY(0.11f + (0.37f * index)) * Matrix4x4.CreateTranslation(0.03f * index, 0.1f * index, (0.6f * index) - 1.2f);
            int row = _builder.Place(rail, 2 + index, in world);
            _builder.Scene.Meshes.BoundsRadius[row] = 16;
            _builder.Scene.Meshes.Pose[row] = pose;
            if (instanced)
            {
                _builder.Scene.Meshes.Flags[row] = MeshFlags.InstancedSkin;
            }
        }
    }

    /// <summary>The mean, in linear light, of 64 pictures shifted over an 8 by 8 grid within the pixel, with no anti-aliasing.</summary>
    private uint[] RenderReference(Renderer renderer)
    {
        float[] sum = new float[Size * Size];
        for (int shot = 0; shot < 64; shot++)
        {
            renderer.SampleShift = new Vector2((((shot % 8) + 0.5f) / 8) - 0.5f, (((shot / 8) + 0.5f) / 8) - 0.5f);
            uint[] pixels = _builder.Render();
            for (int index = 0; index < sum.Length; index++)
            {
                sum[index] += ToLinear(RendererTestsBuilder.Red(pixels[index]));
            }
        }

        renderer.SampleShift = Vector2.Zero;
        uint[] reference = new uint[sum.Length];
        for (int index = 0; index < sum.Length; index++)
        {
            float linear = sum[index] / 64;
            float steps = linear <= 0.0031308f ? linear * 12.92f : (1.055f * MathF.Pow(linear, 1 / 2.4f)) - 0.055f;
            reference[index] = (uint)MathF.Round(steps * 255);
        }

        return reference;
    }

    /// <summary>The mean distance to the reference, in sRGB steps of red, over the pixels where one sample is more than 4 steps off it.</summary>
    private static double EdgeError(uint[] reference, uint[] plain, uint[] pixels)
    {
        long sum = 0;
        int edges = 0;
        for (int index = 0; index < reference.Length; index++)
        {
            int wanted = RendererTestsBuilder.Red(reference[index]);
            if (Math.Abs(RendererTestsBuilder.Red(plain[index]) - wanted) > 4)
            {
                sum += Math.Abs(RendererTestsBuilder.Red(pixels[index]) - wanted);
                edges++;
            }
        }

        return (double)sum / Math.Max(edges, 1);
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
