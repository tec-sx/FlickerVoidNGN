using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Graphics.Tests.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>
/// Coats: materials painted on a thing, kept by place in its own space. The view is from straight above, 16 pixels a metre, and the
/// white 2 m floor fills its middle half.
/// </summary>
public sealed class RendererCoatTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;
    private const int Upward = 2;
    private const uint White = 0xFFFFFFFFu;
    private const uint Black = 0xFF000000u;
    private const uint RedPaint = 0xFF0000FFu;
    private const uint GreenPaint = 0xFF00FF00u;

    // A layer of which there is as much as was painted, whatever it lies on.
    private const string Even = ", \"edge\": 1";

    private static readonly Bounds Floor = new Bounds(new Vector3(-1, 0, -1), new Vector3(1, 0, 1));

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        for (int row = 0; row < _builder.Scene.Coats.Count; row++)
        {
            _builder.Scene.Coats.Coat[row].Dispose();
        }

        _builder.Dispose();
    }

    [Fact]
    public void LiesWhereItWasPainted()
    {
        BuildFloor();
        Coat coat = PaintFloor(place => place.X < 0.03f ? 1 : 0);
        PutOn(0, coat, Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));

        uint[] pixels = _builder.Render();

        for (int y = 17; y < 47; y++)
        {
            for (int x = 17; x < 47; x++)
            {
                // Between the last corner with paint and the first without, a tenth of a metre, it ends somewhere.
                if (x < Middle - 1 || x > Middle + 2)
                {
                    IsRed(pixels, x, y).Should().Be(x < Middle, "half the floor is painted, and this is {0}, {1}", x, y);
                }
            }
        }
    }

    [Fact]
    public void IsAsSmoothAsItsAmountsOverBricksAndSides()
    {
        // A dome that faces up at its top and outward at its rim, painted in black that grows evenly all the way across.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle dome = AddDome(1.5f);
        _builder.Place(dome, 1, Vector3.Zero);
        Coat coat = new Coat();
        for (int side = 0; side < Coat.Sides; side++)
        {
            CoatTestsBuilder.Fill(coat, side, new Bounds(new Vector3(-1, -1.5f, -1), new Vector3(1, 0.1f, 1)), 1, Growing);
        }

        PutOn(0, coat, Matrix4x4.Identity, LoadPaint("Dark", Black, Even));

        uint[] pixels = _builder.Render();

        for (int y = 17; y < 47; y++)
        {
            for (int x = 17; x < 47; x++)
            {
                float across = (x + 0.5f - Middle) / 16;
                float down = (y + 0.5f - Middle) / 16;
                float up = MathF.Sqrt((1.5f * 1.5f) - (across * across) - (down * down)) - 1.5f;
                float left = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, x, y)) / 255f;
                left.Should().BeApproximately(1 - Growing(new Vector3(across, up, down)), 0.012f, "that much is left of the white at {0}, {1}", x, y);
            }
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0.3f, 0)]
    [InlineData(1, 60)]
    public void AnEdgeIsAsSmoothAsThePixelsAreLarge(float over, float slant)
    {
        // The amount grows over so many metres and the paint begins at half of it, within less than a pixel: how much of a row of pixels is painted
        // must follow as the floor moves by parts of one.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.Place(_builder.AddFloorMesh("Floor", false), 1, Matrix4x4.Identity);
        Coat coat = PaintFloor(place => Math.Clamp(0.5f - (place.X / over), 0, 1));
        MaterialHandle red = LoadPaint("Red", RedPaint, ", \"edge\": 0.02");
        LookFrom(90 - slant, 0);
        PutOn(0, coat, Matrix4x4.Identity, red);

        for (int step = 0; step < 8; step++)
        {
            Matrix4x4 world = Matrix4x4.CreateTranslation(step / 8f / 16, 0, 0);
            _builder.Scene.Meshes.World[0] = world;
            _builder.Scene.Coats.World[0] = world;
            uint[] pixels = _builder.Render();
            float painted = 0;
            for (int x = 20; x < 44; x++)
            {
                painted += 1 - (RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, x, Middle)) / 255f);
            }

            painted.Should().BeApproximately(Middle - 20 + (step / 8f), 0.05f);
        }
    }

    [Theory]
    [InlineData(35, 1, 1)]
    [InlineData(-110, 1.6f, 1)]
    [InlineData(20, 1.6f, 1.6f)]
    public void GoesAlongWithItsThing(float degrees, float size, float painted)
    {
        // The thing was painted at the one size and is drawn at the other, turned and moved.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        Matrix4x4 world = Matrix4x4.CreateScale(size) * Matrix4x4.CreateRotationY(degrees * MathF.PI / 180) * Matrix4x4.CreateTranslation(0.1f, 0.3f, -0.2f);
        _builder.Place(_builder.AddFloorMesh("Floor", false), 1, world);
        Coat coat = new Coat(Coat.DefaultCell, new Vector3(painted));
        CoatTestsBuilder.Fill(coat, Upward, Floor, 1, Growing);
        PutOn(0, coat, world, LoadPaint("Dark", Black, Even));

        uint[] pixels = _builder.Render();

        Matrix4x4.Invert(world, out Matrix4x4 back);
        int places = 0;
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            for (int x = 0; x < RendererTestsBuilder.Size; x++)
            {
                Vector3 place = Vector3.Transform(new Vector3((x + 0.5f - Middle) / 16, 0.3f, (y + 0.5f - Middle) / 16), back);
                if (Math.Abs(place.X) < 0.95f && Math.Abs(place.Z) < 0.95f)
                {
                    float left = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, x, y)) / 255f;
                    left.Should().BeApproximately(1 - Growing(place), 0.012f, "that much is left of the white at {0}, {1}", x, y);
                    places++;
                }
            }
        }

        places.Should().BeGreaterThan(800);
    }

    [Fact]
    public void EveryBrickIsFoundAlsoAfterSomeWentAndCame()
    {
        // A square of 18 by 18 bricks, each painted all over or not at all, seen 3.7 pixels to a brick.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle tile = _builder.AddFloorMesh("Tile", false);
        int first = _builder.Place(tile, 1, Vector3.Zero, 8);
        Coat coat = new Coat(Coat.DefaultCell, Vector3.One);
        _builder.Scene.Coats.Add(coat, Matrix4x4.Identity, new MaterialHandle[] { LoadPaint("Red", RedPaint, "") });
        _builder.Scene.Meshes.Coat[first] = 0;
        _builder.Lens = CameraProjection.Orthographic(14, 0.1f, 50);
        LookFrom(90, 0);
        Random random = new Random(7);

        for (int round = 0; round < 4; round++)
        {
            for (int number = 0; number < 324; number++)
            {
                uint key = Coat.KeyOf(Upward, (number % 18) - 9, (number / 18) - 9, 0);
                int brick = coat.Find(key);
                bool painted = random.Next(2) == 0;
                if (painted && brick < 0)
                {
                    brick = coat.Add(key);
                    int channel = coat.AddLayer(brick, 1);
                    for (int corner = 0; corner < Coat.BrickCorners; corner++)
                    {
                        coat.GetSamples(brick)[(corner * Coat.BrickLayers) + channel] = 255;
                    }

                    coat.MarkChanged(brick);
                }
                else if (!painted && brick >= 0)
                {
                    coat.Remove(brick);
                }
            }

            uint[] pixels = _builder.Render();

            for (int number = 0; number < 324; number++)
            {
                float x = (((((number % 18) - 9) * 8) + 4 - Coat.Offset) * 0.1f * 64 / 14) + Middle;
                float y = (((((number / 18) - 9) * 8) + 4 - Coat.Offset) * 0.1f * 64 / 14) + Middle;
                if (x > 1 && y > 1 && x < 63 && y < 63)
                {
                    bool painted = coat.Find(Coat.KeyOf(Upward, (number % 18) - 9, (number / 18) - 9, 0)) >= 0;
                    IsRed(pixels, (int)x, (int)y).Should().Be(painted, "of brick {0} in round {1}", number, round);
                }
            }
        }
    }

    [Theory]
    [InlineData(DebugView.Albedo, 0)]
    [InlineData(DebugView.Normal, 0)]
    [InlineData(DebugView.Material, 0)]
    [InlineData(DebugView.Lit, 0)]
    [InlineData(DebugView.Albedo, 40)]
    [InlineData(DebugView.Normal, 40)]
    [InlineData(DebugView.Lit, 40)]
    public void AllOfItLooksAsAFloorOfItsMaterialDoes(DebugView view, float slant)
    {
        // By the mesh's own uv, which it says are its metres. Slopes both ways, 5 cm high and seen as deep.
        Renderer renderer = _builder.Build();
        renderer.Anisotropy = 1;
        renderer.DebugView = view;
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(0.4f, -1, 0.3f));
        MaterialHandle bricks = LoadBricks();
        int row = _builder.Place(_builder.AddFloorMesh("Floor", false), 1, Vector3.Zero);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { bricks });
        LookFrom(90 - slant, 0);

        uint[] itself = _builder.Render();
        _builder.Scene.Meshes.MaterialCount[row] = 0;
        _builder.Scene.Meshes.Flags[row] = MeshFlags.MetricUv;
        PutOn(row, PaintFloor(place => 1), Matrix4x4.Identity, bricks);
        uint[] painted = _builder.Render();

        Worst(painted, itself, slant).Should().BeLessThanOrEqualTo(4, "one reader reads both");
    }

    [Theory]
    [InlineData(0, 90, 0)]
    [InlineData(1, -90, 0)]
    [InlineData(2, 0, 90)]
    [InlineData(3, 0, -90)]
    [InlineData(4, 0, 0)]
    [InlineData(5, 180, 0)]
    public void APictureStandsUprightOnEverySide(int side, float around, float up)
    {
        // A metre's cube seen from each side in turn, and a picture two metres wide: its corners meet by the cube's middle.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.Place(AddBox(Vector3.One), 1, Vector3.Zero);
        uint bluePaint = 0xFFFF0000u;
        uint[] texels = new uint[16 * 16];
        for (int texel = 0; texel < texels.Length; texel++)
        {
            bool left = texel % 16 < 8;
            texels[texel] = texel < texels.Length / 2 ? (left ? RedPaint : GreenPaint) : (left ? bluePaint : Black);
        }

        _builder.AddPicture("Quarters.dds", 16, 16, texels);
        MaterialHandle quarters = _builder.LoadMaterial("Quarters.slmat", """{ "parameters": { "texture": "Quarters.png", "textureScale": 0.5 } }""");
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, side, new Bounds(new Vector3(-0.5f), new Vector3(0.5f)), 1, place => 1);
        PutOn(0, coat, Matrix4x4.Identity, quarters);
        LookFrom(up, around);

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle + 5).Should().Be(RedPaint, "the picture starts there");
        RendererTestsBuilder.Pixel(pixels, Middle - 5, Middle + 5).Should().Be(GreenPaint);
        RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle - 5).Should().Be(bluePaint);
        RendererTestsBuilder.Pixel(pixels, Middle - 5, Middle - 5).Should().Be(Black);
    }

    [Fact]
    public void TheTwoFacesOfAThinWallArePaintedApart()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        Vector3 size = new Vector3(1, 0.04f, 1);
        _builder.Place(AddBox(size), 1, Vector3.Zero);
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, Upward, new Bounds(-size / 2, size / 2), 1, place => 1);
        PutOn(0, coat, Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));

        uint[] above = _builder.Render();
        LookFrom(-90, 0);
        uint[] below = _builder.Render();

        IsRed(above, Middle, Middle).Should().BeTrue();
        RendererTestsBuilder.Pixel(below, Middle, Middle).Should().Be(White);
    }

    [Fact]
    public void ALaterLayerLiesOverAnEarlierAndADecalOverBoth()
    {
        BuildFloor();
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, Upward, Floor, 9, place => place.X > 0 ? 1 : 0);
        CoatTestsBuilder.Fill(coat, Upward, Floor, 2, place => 1);
        MaterialHandle[] layers = new MaterialHandle[9];
        layers[1] = LoadPaint("Red", RedPaint, "");
        layers[8] = LoadPaint("Green", GreenPaint, "");
        _builder.Scene.Coats.Add(coat, Matrix4x4.Identity, layers);
        _builder.Scene.Meshes.Coat[0] = 0;
        Quaternion laid = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
        _builder.Scene.Decals.Add(new Vector3(0, 0, 0.5f), laid, new Vector3(2, 0.5f, 1), LoadPaint("White", White, ""));

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle - 6, Middle - 6).Should().BeTrue();
        RendererTestsBuilder.Pixel(pixels, Middle + 6, Middle - 6).Should().Be(GreenPaint);
        RendererTestsBuilder.Pixel(pixels, Middle - 6, Middle + 8).Should().Be(White);
        RendererTestsBuilder.Pixel(pixels, Middle + 6, Middle + 8).Should().Be(White);
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(-1, true, false)]
    public void SettlesWhereTheReliefIsLowOrHigh(int settle, bool high, bool low)
    {
        // The floor stands high to the left of its middle and low to its right, and there is a half of the layer everywhere.
        Renderer renderer = BuildRidge();
        renderer.DebugView = DebugView.Albedo;
        PutOn(0, PaintFloor(place => 0.5f), Matrix4x4.Identity, LoadPaint("Moss", Black, ", \"edge\": 0.02, \"settle\": " + settle));

        uint[] pixels = _builder.Render();

        (RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle - 5, Middle)) < 128).Should().Be(high);
        (RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle)) < 128).Should().Be(low);
    }

    [Theory]
    [InlineData(0, 0.02f)]
    [InlineData(1, 0.02f)]
    [InlineData(-1, 0.02f)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public void NoneOfItIsNoneAndAllOfItIsAllHoweverItSettles(int settle, float edge)
    {
        Renderer renderer = BuildRidge();
        renderer.DebugView = DebugView.Albedo;
        string more = FormattableString.Invariant($", \"edge\": {edge}, \"settle\": {settle}");
        PutOn(0, PaintFloor(place => place.Z < 0 ? 1 : 0), Matrix4x4.Identity, LoadPaint("Red", RedPaint, more));

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle - 5, Middle - 6).Should().BeTrue();
        IsRed(pixels, Middle + 5, Middle - 6).Should().BeTrue();
        RendererTestsBuilder.Pixel(pixels, Middle - 5, Middle + 6).Should().Be(White);
        RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle + 6).Should().Be(White);
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(-0.05f)]
    public void ItsEdgeTurnsToTheLightByHowFarItStandsOff(float thickness)
    {
        // More and more of it from left to right: what stands off climbs that way, so it turns to the left, and a hole to the right.
        Renderer renderer = BuildFloor();
        renderer.DebugView = DebugView.Normal;
        string more = FormattableString.Invariant($", \"edge\": 0.5, \"thickness\": {thickness}");
        uint[] bare = _builder.Render();
        PutOn(0, PaintFloor(place => 0.5f + (place.X * 2.5f)), Matrix4x4.Identity, LoadPaint("Red", RedPaint, more));

        uint[] pixels = _builder.Render();

        int flat = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(bare, Middle, Middle));
        int turned = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, Middle, Middle));
        Math.Sign(flat - turned).Should().Be(Math.Sign(thickness));
        Math.Abs(flat - turned).Should().BeGreaterThan(10);
        RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, Middle + 12, Middle)).Should().BeCloseTo(flat, 1, "where all of it is there it is flat");
        RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, Middle - 12, Middle)).Should().BeCloseTo(flat, 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.1f)]
    public void AHolesFarSideHidesSomeOfItsFloor(float thickness)
    {
        // A band of black across the white floor, 25 cm wide. Seen from 45 degrees up, one 10 cm deep loses 7 cm of the picture's
        // height, or 9 pixels here, to its far side.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.Place(_builder.AddFloorMesh("Floor", false), 1, Vector3.Zero);
        string more = FormattableString.Invariant($", \"edge\": 0.02, \"thickness\": {thickness}");
        PutOn(0, PaintFloor(place => 1.5f - (Math.Abs(place.Z) * 8)), Matrix4x4.Identity, LoadPaint("Dark", Black, more));
        _builder.Lens = CameraProjection.Orthographic(0.5f, 0.1f, 50);
        LookFrom(45, 0);

        uint[] pixels = _builder.Render();

        int black = 0;
        int side = 0;
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            int light = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle, y));
            black += light < 20 ? 1 : 0;
            side += light >= 20 && light < 235 ? 1 : 0;
        }

        float hidden = -thickness * MathF.Sqrt(0.5f) * 128;
        black.Should().BeCloseTo((int)(0.25f * MathF.Sqrt(0.5f) * 128 - hidden), 3);
        side.Should().BeCloseTo((int)hidden, 3);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-0.1f, false)]
    public void AHoleBreaksOutInPiecesNotInGrains(float thickness, bool grains)
    {
        // Not quite enough of the layer to show anywhere but where its relief stands highest, in single texels 4 mm wide. A film shows
        // at each of them; what breaks out 10 cm deep does not come off in crumbs of 4 mm.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.Place(_builder.AddFloorMesh("Floor", false), 1, Vector3.Zero);
        byte[] heights = new byte[64 * 64];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            heights[texel] = texel % 64 % 8 == 3 && texel / 64 % 8 == 5 ? (byte)255 : (byte)128;
        }

        _builder.AddRelief("Dark.relief.dds", 64, heights);
        string more = FormattableString.Invariant($", \"textureScale\": 4, \"reliefDepth\": 0.01, \"edge\": 0.02, \"thickness\": {thickness}");
        PutOn(0, PaintFloor(place => 0.47f), Matrix4x4.Identity, LoadPaint("Dark", Black, more));
        _builder.Lens = CameraProjection.Orthographic(0.25f, 0.1f, 50);
        LookFrom(90, 0);

        uint[] pixels = _builder.Render();

        int dark = 0;
        foreach (uint pixel in pixels)
        {
            dark += RendererTestsBuilder.Green(pixel) < 200 ? 1 : 0;
        }

        (dark > 0).Should().Be(grains, "{0} of the pixels are dark", dark);
    }

    [Fact]
    public void LiesOnGlassSeenFromEitherSide()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, new Vector3(0, -2, 0));
        int row = _builder.Place(AddBox(new Vector3(1, 0.02f, 1)), 2, Vector3.Zero);
        MaterialHandle bottle = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Bottle.slmat").Handle;
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { bottle });
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, Upward, new Bounds(new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0.01f, 0.5f)), 1, place => place.X < 0 ? 1 : 0);

        uint[] clear = _builder.Render();
        PutOn(row, coat, Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));
        uint[] painted = _builder.Render();
        LookFrom(-90, 0);
        uint[] behind = _builder.Render();

        uint paint = RendererTestsBuilder.Pixel(painted, Middle - 5, Middle);
        uint through = RendererTestsBuilder.Pixel(behind, Middle - 5, Middle);
        RendererTestsBuilder.Red(paint).Should().BeGreaterThan(RendererTestsBuilder.Green(paint) + 60, "red paint hides what is behind it");
        RendererTestsBuilder.Red(through).Should().BeGreaterThan(RendererTestsBuilder.Green(through) + 40, "it is seen through the pane from below, out of the sun");
        RendererTestsBuilder.Pixel(painted, Middle + 5, Middle).Should().Be(RendererTestsBuilder.Pixel(clear, Middle + 5, Middle), "beside it the glass is clear");
        renderer.Context.Statistics.LaidDraws.Should().Be(1);
    }

    [Fact]
    public void LiesOnlyOnWhatNamesIt()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int left = _builder.Place(floor, 1, new Vector3(-1, 0, 0));
        _builder.Place(floor, 2, new Vector3(1, 0, 0));
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, Upward, new Bounds(new Vector3(-2, 0, -1), new Vector3(2, 0, 1)), 1, place => 1);
        PutOn(left, coat, Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle - 5, Middle).Should().BeTrue();
        RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle).Should().Be(White);
        renderer.Context.Statistics.LaidDraws.Should().Be(1);
    }

    [Fact]
    public void AFrameThatSeesNoneIsDrawnAsWithoutAny()
    {
        Renderer renderer = BuildFloor();
        renderer.DebugView = DebugView.Lit;
        uint[] without = _builder.Render();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        Coat elsewhere = new Coat();
        CoatTestsBuilder.Fill(elsewhere, Upward, new Bounds(new Vector3(5, 0, -1), new Vector3(6, 0, 1)), 1, place => 1);
        PutOn(0, elsewhere, Matrix4x4.Identity, red);
        _builder.Scene.Coats.Add(new Coat(), Matrix4x4.Identity, new MaterialHandle[] { red });

        uint[] with = _builder.Render();

        with.Should().Equal(without);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
        renderer.Context.Statistics.Coats.Should().Be(2);
        renderer.Context.Statistics.CoatsDrawn.Should().Be(0, "the floor has no paint on it");
    }

    [Fact]
    public void WhereNothingWasPaintedTheFloorStaysAsItWasToTheBit()
    {
        Renderer renderer = BuildRidge();
        renderer.DebugView = DebugView.Lit;
        uint[] without = _builder.Render();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        PutOn(0, PaintFloor(place => place.X < -0.5f ? 1 : 0), Matrix4x4.Identity, red);

        uint[] with = _builder.Render();

        renderer.Context.Statistics.LaidDraws.Should().Be(1);
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            for (int x = Middle - 5; x < RendererTestsBuilder.Size; x++)
            {
                RendererTestsBuilder.Pixel(with, x, y).Should().Be(RendererTestsBuilder.Pixel(without, x, y), "at {0}, {1}", x, y);
            }
        }
    }

    [Fact]
    public void ALayerWithoutAMaterialIsNotDrawn()
    {
        BuildFloor();
        Coat coat = PaintFloor(place => 1);
        CoatTestsBuilder.Fill(coat, Upward, Floor, 4, place => 1);
        PutOn(0, coat, Matrix4x4.Identity, MaterialHandle.None);

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(White, "the first is missing, and the fourth was never named");
    }

    [Fact]
    public void LeavesTheCopiesOfABatchAlone()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.AddBatch(_builder.AddFloorMesh("Floor", false), 1, 1, new Vector3[] { Vector3.Zero });
        _builder.Scene.Coats.Add(PaintFloor(place => 1), Matrix4x4.Identity, new MaterialHandle[] { LoadPaint("Red", RedPaint, "") });

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(White);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Fact]
    public void AreOffWhereTheRendererSaysSo()
    {
        Renderer renderer = BuildFloor();
        uint[] without = _builder.Render();
        PutOn(0, PaintFloor(place => 1), Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));

        uint[] with = _builder.Render();
        renderer.Coats = false;
        uint[] off = _builder.Render();

        with.Should().NotEqual(without);
        off.Should().Equal(without);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Theory]
    [InlineData(float.NaN, 0.1f)]
    [InlineData(0, 0.1f)]
    [InlineData(1, 0)]
    [InlineData(1, float.NaN)]
    public void ARowWithoutAPlaceIsLeftOutAndTold(float size, float cell)
    {
        Renderer renderer = BuildFloor();
        uint[] without = _builder.Render();
        Coat coat = new Coat(cell, Vector3.One);
        int brick = coat.Add(Coat.KeyOf(Upward, 0, 0, 0));
        coat.AddLayer(brick, 1);
        coat.GetSamples(brick).Fill(255);
        PutOn(0, coat, Matrix4x4.CreateScale(size), LoadPaint("Red", RedPaint, ""));

        uint[] with = _builder.Render();

        with.Should().Equal(without);
        renderer.Context.Odd.Coats.Should().Be(1);
        renderer.Context.Odd.Describe().Should().Contain("1 coat");
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        BuildFloor();
        PutOn(0, PaintFloor(place => 0.5f), Matrix4x4.Identity, LoadPaint("Red", RedPaint, ""));
        _builder.RenderFrames(3);

        long bytes = _builder.MeasureRender();

        bytes.Should().Be(0);
    }

    /// <summary>An even way from little to much of it over what the tests look at.</summary>
    private static float Growing(Vector3 place)
    {
        return 0.55f + (place.X * 0.2f) + (place.Y * 0.1f) + (place.Z * 0.2f);
    }

    /// <summary>A coat of one layer on the floor, as much at each place as the function says.</summary>
    private static Coat PaintFloor(Func<Vector3, float> amount)
    {
        Coat coat = new Coat();
        CoatTestsBuilder.Fill(coat, Upward, Floor, 1, amount);
        return coat;
    }

    private void PutOn(int row, Coat coat, in Matrix4x4 world, MaterialHandle layer)
    {
        int coatRow = _builder.Scene.Coats.Add(coat, world, new MaterialHandle[] { layer });
        _builder.Scene.Meshes.Coat[row] = coatRow;
    }

    /// <summary>A white floor seen by its colours alone.</summary>
    private Renderer BuildFloor()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, Vector3.Zero);
        return renderer;
    }

    /// <summary>A white floor that stands high to the left of its middle and low to its right.</summary>
    private Renderer BuildRidge()
    {
        Renderer renderer = BuildFloor();
        _builder.AddPicture("Ridge.dds", 1, 1, new uint[] { White });
        byte[] heights = new byte[32 * 32];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            heights[texel] = texel % 32 < 16 ? (byte)255 : (byte)0;
        }

        _builder.AddRelief("Ridge.relief.dds", 32, heights);
        MaterialHandle ridge = _builder.LoadMaterial("Ridge.slmat", """{ "parameters": { "texture": "Ridge.png", "reliefDepth": 0.05 } }""");
        _builder.Scene.Meshes.SetMaterials(0, new MaterialHandle[] { ridge });
        return renderer;
    }

    private MaterialHandle LoadBricks()
    {
        uint[] colors = new uint[32 * 32];
        byte[] heights = new byte[32 * 32];
        for (int texel = 0; texel < colors.Length; texel++)
        {
            uint across = (uint)(texel % 32 * 255 / 31);
            uint down = (uint)(texel / 32 * 255 / 31);
            colors[texel] = Black | across | (down << 8) | (128u << 16);
            float x = ((texel % 32) + 0.5f) / 32;
            float y = ((texel / 32) + 0.5f) / 32;
            heights[texel] = (byte)(MathF.Sin(x * MathF.PI) * MathF.Sin(y * MathF.PI) * (1.2f - x) * (0.4f + (0.6f * y)) * 255);
        }

        _builder.AddPicture("Bricks.dds", 32, 32, colors);
        _builder.AddRelief("Bricks.relief.dds", 32, heights);
        return _builder.LoadMaterial("Bricks.slmat", """
            { "parameters": { "texture": "Bricks.png", "reliefDepth": 0.05, "parallax": 1, "tint": [1, 0.8, 0.6], "specular": 0.5 } }
            """);
    }

    /// <summary>A material of one colour, with more parameters after its picture.</summary>
    private MaterialHandle LoadPaint(string name, uint color, string more)
    {
        _builder.AddPicture(name + ".dds", 1, 1, new uint[] { color });
        return _builder.LoadMaterial(name + ".slmat", "{ \"parameters\": { \"texture\": \"" + name + ".png\"" + more + " } }");
    }

    /// <summary>The top of a ball of that radius over the floor's square, its highest place at the origin.</summary>
    private MeshHandle AddDome(float radius)
    {
        const int Cells = 64;
        Vector3[] positions = new Vector3[(Cells + 1) * (Cells + 1)];
        VertexAttributes[] attributes = new VertexAttributes[positions.Length];
        uint[] indices = new uint[Cells * Cells * 6];
        int index = 0;
        for (int vertex = 0; vertex < positions.Length; vertex++)
        {
            float x = (vertex % (Cells + 1) * 2f / Cells) - 1;
            float z = (vertex / (Cells + 1) * 2f / Cells) - 1;
            float y = MathF.Sqrt((radius * radius) - (x * x) - (z * z));
            positions[vertex] = new Vector3(x, y - radius, z);
            attributes[vertex] = new VertexAttributes(new Vector3(x, y, z) / radius, new Vector2(x, z));
            if (vertex % (Cells + 1) < Cells && vertex / (Cells + 1) < Cells)
            {
                uint corner = (uint)vertex;
                uint[] square = new uint[] { corner, corner + 1, corner + Cells + 1, corner + 1, corner + Cells + 2, corner + Cells + 1 };
                square.CopyTo(indices, index);
                index += 6;
            }
        }

        return AddMesh("Dome", positions, attributes, indices);
    }

    /// <summary>A box of that size about its middle.</summary>
    private MeshHandle AddBox(Vector3 size)
    {
        Vector3[] positions = new Vector3[24];
        VertexAttributes[] attributes = new VertexAttributes[24];
        uint[] indices = new uint[36];
        for (int side = 0; side < 6; side++)
        {
            Vector3 normal = CoatTestsBuilder.TurnTo(side, new Vector3(0, 0, side % 2 == 0 ? 1 : -1));
            Vector3 across = CoatTestsBuilder.TurnTo(side, Vector3.UnitX);
            Vector3 up = Vector3.Cross(normal, across);
            for (int corner = 0; corner < 4; corner++)
            {
                float right = corner == 1 || corner == 2 ? 1 : -1;
                float top = corner >= 2 ? 1 : -1;
                positions[(side * 4) + corner] = (normal + (across * right) + (up * top)) * size / 2;
                attributes[(side * 4) + corner] = new VertexAttributes(normal, new Vector2(right, top));
            }

            uint first = (uint)(side * 4);
            uint[] square = new uint[] { first, first + 2, first + 1, first, first + 3, first + 2 };
            square.CopyTo(indices, side * 6);
        }

        return AddMesh("Box", positions, attributes, indices);
    }

    private MeshHandle AddMesh(string name, Vector3[] positions, VertexAttributes[] attributes, uint[] indices)
    {
        MeshPart part = new MeshPart(0, indices.Length, 0, positions.Length);
        part.BaseColor = Vector4.One;
        MeshData data = new MeshData();
        data.Positions = positions;
        data.Attributes = attributes;
        data.Indices = indices;
        data.Parts = new MeshPart[] { part };
        return _builder.Graphics.Meshes.Add(name, data).Handle;
    }

    /// <summary>Looks at the origin from that many degrees up, after a turn of so many about the way up: from +Z at none, from +X at 90.</summary>
    private void LookFrom(float up, float around)
    {
        Quaternion turn = Quaternion.CreateFromYawPitchRoll(around * MathF.PI / 180, -up * MathF.PI / 180, 0);
        Vector3 back = Vector3.Transform(Vector3.UnitZ, turn);
        CameraSetup camera = CameraSetup.FromPose(_builder.Lens, back * 10, turn);
        _builder.Scene.CameraCount = 0;
        _builder.Scene.AddCamera(camera);
    }

    /// <summary>Whether the pixel is red paint and nothing else.</summary>
    private static bool IsRed(uint[] pixels, int x, int y)
    {
        uint pixel = RendererTestsBuilder.Pixel(pixels, x, y);
        return RendererTestsBuilder.Red(pixel) > 200 && RendererTestsBuilder.Green(pixel) < 55 && RendererTestsBuilder.Blue(pixel) < 55;
    }

    /// <summary>The most a channel differs between two pictures of the floor seen at a slant, leaving out the two pixels along its rim.</summary>
    private static int Worst(uint[] pixels, uint[] others, float slant)
    {
        int worst = 0;
        int down = (int)(16 * MathF.Cos(slant * MathF.PI / 180)) - 2;
        for (int y = Middle - down; y < Middle + down; y++)
        {
            for (int x = Middle - 14; x < Middle + 14; x++)
            {
                uint pixel = RendererTestsBuilder.Pixel(pixels, x, y);
                uint other = RendererTestsBuilder.Pixel(others, x, y);
                int red = Math.Abs(RendererTestsBuilder.Red(pixel) - RendererTestsBuilder.Red(other));
                int green = Math.Abs(RendererTestsBuilder.Green(pixel) - RendererTestsBuilder.Green(other));
                int blue = Math.Abs(RendererTestsBuilder.Blue(pixel) - RendererTestsBuilder.Blue(other));
                worst = Math.Max(worst, Math.Max(red, Math.Max(green, blue)));
            }
        }

        return worst;
    }
}
