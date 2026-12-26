using System.Numerics;

using Straylight.Editor.Core.Overlays;

namespace Straylight.Editor.Core.Tests.Overlays;

public sealed class OverlayPassTests : IDisposable
{
    private const int Size = OverlayPassTestsBuilder.TargetSize;
    private const int Centre = Size / 2;

    private static readonly Vector4 Green = new(0, 1, 0, 1);

    private readonly OverlayPassTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void DrawsItsTrianglesInTheirColour()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(static overlay => overlay.AddTriangle(new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(0, 1, 0), Green));

        uint[] pixels = _builder.Render();

        OverlayPassTestsBuilder.Channels(pixels[(Centre * Size) + Centre]).Should().Be(((byte)0, (byte)255, (byte)0));
        OverlayPassTestsBuilder.Channels(pixels[0]).Should().Be(((byte)0, (byte)0, (byte)0));
    }

    [Fact]
    public void DrawsLinesAsWideAsAsked()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(static overlay => overlay.AddLine(new Vector3(-2, 0, 0), new Vector3(2, 0, 0), Green, 5));

        uint[] pixels = _builder.Render();

        int covered = 0;
        for (int row = 0; row < Size; row++)
        {
            (byte red, byte green, byte blue) pixel = OverlayPassTestsBuilder.Channels(pixels[(row * Size) + Centre]);
            if (pixel.green > 128)
            {
                covered++;
            }
        }

        covered.Should().BeInRange(4, 6);
    }

    [Fact]
    public void AThinLineFadesAtItsEdgesAndCoversItsWidthInAll()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(static overlay => overlay.AddLine(new Vector3(-2, 0.013f, 0), new Vector3(2, 0.013f, 0), Green, 1));

        uint[] pixels = _builder.Render();

        float covered = 0;
        int touched = 0;
        for (int row = 0; row < Size; row++)
        {
            (byte red, byte green, byte blue) pixel = OverlayPassTestsBuilder.Channels(pixels[(row * Size) + Centre]);
            byte background = OverlayPassTestsBuilder.Channels(_builder.Empty[(row * Size) + Centre]).Green;
            covered += (pixel.green - background) / 255f;
            if (pixel.green > background)
            {
                touched++;
            }
        }

        // A line a pixel wide between two rows is shared by them, never lost or doubled.
        covered.Should().BeInRange(0.7f, 1.3f);
        touched.Should().BeInRange(1, 3);
    }

    [Fact]
    public void WhatStandsBeforeALineOnASurfaceHidesIt()
    {
        // Four metres of a box before a line of ten, seen from 10 m.
        _builder.Entities = "{ \"id\": \"0000000000000001\", \"name\": \"Box\", \"transform\": { \"position\": [0, -1, 0] }, \"solid\": { \"box\": [4, 2, 0.5] } }";
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        Vector3 left = new Vector3(-5, 0, -1);
        Vector3 right = new Vector3(5, 0, -1);
        _builder.WithOverlay(overlay => overlay.AddLine(left, right, Green, 3));
        bool[] plain = FindGreen();

        _builder.WithOverlay(overlay => overlay.AddSurfaceLine(left, right, Green, 3));
        bool[] hidden = FindGreen();
        _builder.WithOverlay(overlay => overlay.AddSurfaceLine(new Vector3(-0.8f, 0, 0.25f), new Vector3(0.8f, 0, 0.25f), Green, 3));
        bool[] before = FindGreen();

        plain[Centre].Should().BeTrue("a line that lies on nothing is drawn over everything");
        hidden[Centre].Should().BeFalse();
        hidden[Centre - 7].Should().BeFalse();
        hidden[Centre + 7].Should().BeFalse();
        hidden[Centre - 20].Should().BeTrue();
        hidden[Centre + 20].Should().BeTrue();
        before[Centre].Should().BeTrue("that one lies on the box's front");
        before[Centre - 4].Should().BeTrue();
    }

    [Theory]
    [InlineData(-0.12f, 3)]
    [InlineData(-0.12f, 30)]
    [InlineData(-0.6f, 6)]
    [InlineData(-1.4f, 6)]
    public void WhatALineLiesOnDoesNotHideIt(float pitch, float distance)
    {
        // Lines every way over a floor, seen from right over it to nearly along it.
        _builder.Entities = "{ \"id\": \"0000000000000001\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -0.1, 0] }, \"solid\": { \"box\": [200, 0.1, 200] } }";
        _builder.Camera.LookAt(Vector3.Zero, 0.4f, pitch, distance);
        for (int way = 0; way < 16; way++)
        {
            float angle = way * MathF.PI / 8;
            Vector3 half = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * distance * 0.2f;
            Vector3 middle = way < 8 ? Vector3.Zero : new Vector3(-half.Z, 0, half.X) * 2.2f;
            _builder.WithOverlay(overlay => overlay.AddLine(middle - half, middle + half, Green, 2));
            float all = SumGreen();

            _builder.WithOverlay(overlay => overlay.AddSurfaceLine(middle - half, middle + half, Green, 2));

            all.Should().BeGreaterThan(3);
            SumGreen().Should().BeInRange(all * 0.99f, all * 1.01f, "it goes over the floor at an angle of {0} about {1}", angle, middle);
        }

        // One pixel's worth under it, as a floor is that has boards laid on it.
        Vector3 under = new Vector3(0, -_builder.Camera.WorldUnitsPerPixel(Vector3.Zero, Size), 0);
        _builder.WithOverlay(overlay => overlay.AddSurfaceLine(under - (Vector3.UnitX * distance * 0.2f), under + (Vector3.UnitX * distance * 0.2f), Green, 2));
        SumGreen().Should().Be(0, "that one is under the floor");
    }

    [Fact]
    public void ADashedLineLeavesGaps()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(static overlay => overlay.AddDashedLine(new Vector3(-2, 0, 0), new Vector3(2, 0, 0), Green, 3, 6, 4));

        uint[] pixels = _builder.Render();

        int drawn = 0;
        int clear = 0;
        int runs = 0;
        bool wasDrawn = false;
        for (int column = 0; column < Size; column++)
        {
            bool isDrawn = OverlayPassTestsBuilder.Channels(pixels[(Centre * Size) + column]).Green > 128;
            if (isDrawn && !wasDrawn)
            {
                runs++;
            }

            wasDrawn = isDrawn;
            if (isDrawn)
            {
                drawn++;
            }
            else
            {
                clear++;
            }
        }

        runs.Should().BeGreaterThan(1);
        drawn.Should().BeGreaterThan(clear / 4);
    }

    [Fact]
    public void AHatchedFillIsStripedOnTheScreen()
    {
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(static overlay =>
        {
            Vector3[] corners = [new(-2, -2, 0), new(2, -2, 0), new(2, 2, 0), new(-2, 2, 0)];
            overlay.AddFill(corners, Green, hatched: true);
        });

        uint[] pixels = _builder.Render();

        int strong = 0;
        int faint = 0;
        for (int column = Centre - 9; column < Centre + 9; column++)
        {
            byte green = OverlayPassTestsBuilder.Channels(pixels[(Centre * Size) + column]).Green;
            green.Should().BeGreaterThan(40, "the gaps between the stripes keep some of the colour");
            if (green > 230)
            {
                strong++;
            }
            else if (green < 190)
            {
                faint++;
            }
        }

        strong.Should().BeGreaterThan(3);
        faint.Should().BeGreaterThan(5);
    }

    [Fact]
    public void DrawsIconsInTheirColourWhereTheyAre()
    {
        Vector4 red = new(1, 0, 0, 1);
        _builder.Camera.LookAt(Vector3.Zero, 0, 0, 10);
        _builder.WithOverlay(overlay => overlay.AddIcon(Vector3.Zero, EditorIcon.PointLight, red));

        uint[] pixels = _builder.Render();

        // The middle of the bulb is solid; the icon is a few dozen pixels across, so the corners stay clear.
        (byte red, byte green, byte blue) middle = OverlayPassTestsBuilder.Channels(pixels[((Centre - 4) * Size) + Centre]);
        middle.red.Should().BeGreaterThan(200);
        middle.green.Should().BeLessThan(30);
        pixels[0].Should().Be(_builder.Background);
    }

    // Which columns the picture has green in, on its middle row.
    private bool[] FindGreen()
    {
        uint[] pixels = _builder.Render();
        bool[] found = new bool[Size];
        for (int column = 0; column < Size; column++)
        {
            found[column] = IsGreen(pixels[(Centre * Size) + column]);
        }

        return found;
    }

    // How many pixels' worth of green there is, with the soft edges.
    private float SumGreen()
    {
        float sum = 0;
        foreach (uint pixel in _builder.Render())
        {
            (byte red, byte green, _) = OverlayPassTestsBuilder.Channels(pixel);
            sum += Math.Max(green - red - 10, 0) / 245f;
        }

        return sum;
    }

    // The things of a scene are grey.
    private static bool IsGreen(uint pixel)
    {
        (byte red, byte green, byte blue) = OverlayPassTestsBuilder.Channels(pixel);
        return green > red + 100 && green > blue + 100;
    }
}
