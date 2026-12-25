using System.Globalization;
using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;

namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>
/// A material's parallax: its relief seen as depth. The floor's picture is a texel wide line, a relief 10 cm deep under it, and the
/// view half a metre high, so a texel is 4 pixels and the deepest place 13.
/// </summary>
public sealed class RendererParallaxTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;
    private const int Texels = 64;
    private const float Close = 0.5f;

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.5f, 4.5f)]
    [InlineData(1, 9)]
    public void ShowsThePictureAsDeepAsItsReliefLies(float parallax, float lower)
    {
        // All of the relief lies 10 cm under the floor, which a view from 45 degrees up sees 7 cm, or 9 pixels, lower.
        Renderer renderer = Build(parallax, Even(0));
        LookFrom(45);
        renderer.DebugView = DebugView.Albedo;

        uint[] pixels = _builder.Render();

        float line = FindLine(pixels);
        line.Should().BeApproximately(Middle + lower, 1);
    }

    [Fact]
    public void ShowsWhatStandsHighWhereItIs()
    {
        Renderer renderer = Build(1, Even(255));
        LookFrom(45);
        renderer.DebugView = DebugView.Albedo;

        uint[] pixels = _builder.Render();

        FindLine(pixels).Should().BeApproximately(Middle, 1, "the relief's top is the floor itself");
    }

    [Theory]
    [InlineData(DebugView.Depth)]
    [InlineData(DebugView.ObjectDepth)]
    [InlineData(DebugView.Motion)]
    public void LeavesTheDepthAndTheMotionOfTheFloor(DebugView view)
    {
        Renderer renderer = Build(1, Ridge());
        LookFrom(45);
        renderer.DebugView = view;

        uint[] deep = _builder.RenderFrames(2);
        renderer.Parallax = false;
        uint[] flat = _builder.RenderFrames(2);

        deep.Should().Equal(flat, "outlines, fog and shadows see the floor, not its relief");
    }

    [Fact]
    public void DrawsAMaterialWithoutItAsItDoesWithAllParallaxOff()
    {
        Renderer renderer = Build(0, Ridge());
        LookFrom(45);

        uint[] with = _builder.Render();
        renderer.Parallax = false;
        uint[] without = _builder.Render();

        with.Should().Equal(without);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Fact]
    public void IsOffWhereTheRendererSaysSo()
    {
        Renderer renderer = Build(1, Ridge());
        LookFrom(45);

        uint[] deep = _builder.Render();
        int laid = renderer.Context.Statistics.LaidDraws;
        renderer.Parallax = false;
        uint[] flat = _builder.Render();

        deep.Should().NotEqual(flat);
        laid.Should().Be(1, "only what has depth is drawn by the costlier shader");
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Fact]
    public void DrawsAReliefTooSmallToSeeAsFlatAsBefore()
    {
        // The whole floor at 16 pixels a metre, its 1 mm of relief a 64th of a pixel. The software GPU blends along the slant only
        // for a picture read without its own gradients, so it filters plainly here.
        Renderer renderer = Build(1, Ridge(), 0.001f);
        renderer.Anisotropy = 1;
        _builder.Lens = CameraProjection.Orthographic(4, 0.1f, 50);
        LookFrom(45);

        uint[] deep = _builder.Render();
        renderer.Parallax = false;
        uint[] flat = _builder.Render();

        int most = 0;
        for (int pixel = 0; pixel < deep.Length; pixel++)
        {
            int difference = Math.Abs(RendererTestsBuilder.Red(deep[pixel]) - RendererTestsBuilder.Red(flat[pixel]));
            most = Math.Max(most, difference);
        }

        most.Should().BeLessThanOrEqualTo(2, "both shaders read the same paint and the same light");
    }

    [Fact]
    public void AHighPlaceThrowsItsShadowOnTheLowOneBesideIt()
    {
        // High to the left of the middle, low to its right, seen from straight above: the shadow of the 10 cm is 13 pixels long.
        Renderer renderer = Build(1, Ridge());
        _builder.AddCamera();
        renderer.Mood.Ambient = 0;
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(1, -1, 0));

        uint[] slanted = _builder.Render();
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(-1, -1, 0));
        uint[] fromTheRight = _builder.Render();
        renderer.Mood.SunDirection = -Vector3.UnitY;
        uint[] noon = _builder.Render();

        int inShadow = RedAt(slanted, Middle + 7);
        int beyond = RedAt(slanted, Middle + 24);
        inShadow.Should().BeLessThan(beyond / 2, "the high place stands between it and the sun");
        RedAt(fromTheRight, Middle + 7).Should().BeGreaterThan(inShadow * 2, "nothing stands to its right");
        RedAt(noon, Middle + 8).Should().BeCloseTo(RedAt(noon, Middle + 24), 6, "a sun from above throws none");
    }

    [Fact]
    public void LittleOfTheLightAroundReachesIntoANarrowGap()
    {
        Renderer renderer = Build(1, Gap());
        _builder.AddCamera();
        renderer.Mood.SunIntensity = 0;
        renderer.Mood.MoonIntensity = 0;

        uint[] pixels = _builder.Render();

        RedAt(pixels, Middle).Should().BeLessThan(RedAt(pixels, Middle - 20) - 10);
    }

    [Fact]
    public void ACutoutsPaintStaysWhereItsHolesAre()
    {
        Renderer renderer = Build(1, Even(0), 0.1f, 0.5f);
        LookFrom(45);
        renderer.DebugView = DebugView.Albedo;

        uint[] pixels = _builder.Render();

        FindLine(pixels).Should().BeApproximately(Middle, 1);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Fact]
    public void AMastersOwnLayerGoesDownWithThePaint()
    {
        // The Surface master's layer is the line, over a picture of one colour.
        Renderer renderer = _builder.Build();
        _builder.AddPicture("Plain.dds", 1, 1, new uint[] { 0xFF000000u });
        _builder.AddPicture("Line.dds", Texels, Texels, Line());
        _builder.AddRelief("Plain.relief.dds", Texels, Even(0));
        MaterialHandle material = _builder.LoadMaterial("Layered.slmat", """
            { "parent": "Engine/Rendering/Masters/Surface.slmaster", "parameters": { "texture": "Plain.png", "reliefDepth": 0.1, "parallax": 1, "layer": "Line.png", "layerTint": [1, 1, 1], "layerAmount": 1 } }
            """);
        AddFloor(material);
        _builder.Lens = CameraProjection.Orthographic(Close, 0.1f, 50);
        LookFrom(45);
        renderer.DebugView = DebugView.Albedo;

        uint[] pixels = _builder.Render();

        FindLine(pixels).Should().BeApproximately(Middle + 9, 1);
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        Build(1, Ridge());
        LookFrom(45);
        _builder.RenderFrames(3);

        long bytes = _builder.MeasureRender();

        bytes.Should().Be(0);
    }

    /// <summary>The floor in the lined picture over the relief given, 10 cm deep, seen half a metre of it at once.</summary>
    private Renderer Build(float parallax, byte[] heights, float depth = 0.1f, float cutoff = 0)
    {
        Renderer renderer = _builder.Build();
        _builder.AddPicture("Lined.dds", Texels, Texels, Line());
        _builder.AddRelief("Lined.relief.dds", Texels, heights);
        string json = string.Create(CultureInfo.InvariantCulture, $$"""{ "parameters": { "texture": "Lined.png", "reliefDepth": {{depth}}, "parallax": {{parallax}}, "cutoff": {{cutoff}} } }""");
        MaterialHandle material = _builder.LoadMaterial("Lined.slmat", json);
        AddFloor(material);
        _builder.Lens = CameraProjection.Orthographic(Close, 0.1f, 50);
        return renderer;
    }

    private void AddFloor(MaterialHandle material)
    {
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { material });
    }

    /// <summary>Looks at the floor's middle from that many degrees up, toward -Z.</summary>
    private void LookFrom(float degrees)
    {
        float angle = degrees * MathF.PI / 180;
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle);
        Vector3 back = new Vector3(0, MathF.Sin(angle), MathF.Cos(angle));
        CameraSetup camera = CameraSetup.FromPose(_builder.Lens, back * 10, turn);
        _builder.Scene.CameraCount = 0;
        _builder.Scene.AddCamera(camera);
    }

    /// <summary>Black but for a white line along x at the floor's middle.</summary>
    private static uint[] Line()
    {
        uint[] colors = new uint[Texels * Texels];
        for (int texel = 0; texel < colors.Length; texel++)
        {
            int row = texel / Texels;
            colors[texel] = row == Texels / 2 || row == (Texels / 2) - 1 ? 0xFFFFFFFFu : 0xFF000000u;
        }

        return colors;
    }

    private static byte[] Even(byte height)
    {
        byte[] heights = new byte[Texels * Texels];
        Array.Fill(heights, height);
        return heights;
    }

    /// <summary>High to the left of the middle and low to its right.</summary>
    private static byte[] Ridge()
    {
        byte[] heights = new byte[Texels * Texels];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            heights[texel] = texel % Texels < Texels / 2 ? (byte)255 : (byte)0;
        }

        return heights;
    }

    /// <summary>High but for a gap of two texels at the middle.</summary>
    private static byte[] Gap()
    {
        byte[] heights = new byte[Texels * Texels];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            int column = texel % Texels;
            heights[texel] = column == Texels / 2 || column == (Texels / 2) - 1 ? (byte)0 : (byte)255;
        }

        return heights;
    }

    /// <summary>The middle of the bright rows of the picture's middle column.</summary>
    private static float FindLine(uint[] pixels)
    {
        float sum = 0;
        float rows = 0;
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            uint pixel = RendererTestsBuilder.Pixel(pixels, Middle, y);
            float light = RendererTestsBuilder.Red(pixel) / 255f;
            sum += light * (y + 0.5f);
            rows += light;
        }

        rows.Should().BeGreaterThan(1, "the line is in the picture");
        return sum / rows;
    }

    /// <summary>The red of a pixel on the white line.</summary>
    private static int RedAt(uint[] pixels, int x)
    {
        return RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, x, Middle));
    }
}
