using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Rendering.Debug;
using Straylight.Engine.Graphics.Rendering.Decals;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Tests.Rendering;

/// <summary>
/// Decals: boxes that lay a material on what stands in them. The view is from straight above, 16 pixels a metre, and the white 2 m
/// floor fills its middle half; a decal laid on it (<see cref="Laid"/>) shows its picture upright.
/// </summary>
public sealed class RendererDecalTests : IDisposable
{
    private const int Middle = RendererTestsBuilder.Size / 2;
    private const uint White = 0xFFFFFFFFu;
    private const uint Black = 0xFF000000u;
    private const uint RedPaint = 0xFF0000FFu;
    private const uint GreenPaint = 0xFF00FF00u;

    private static readonly Quaternion Laid = Turned(0);

    private readonly RendererTestsBuilder _builder = new RendererTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LiesInItsBoxOnWhatFacesIt()
    {
        BuildFloor();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        _builder.Scene.Decals.Add(new Vector3(0.25f, 0, -0.25f), Laid, new Vector3(1, 0.5f, 1), red);

        uint[] pixels = _builder.Render();

        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            for (int x = 0; x < RendererTestsBuilder.Size; x++)
            {
                bool inside = x >= 28 && x < 44 && y >= 24 && y < 32;
                IsRed(pixels, x, y).Should().Be(inside, "the box is 16 by 8 pixels, and this is {0}, {1}", x, y);
            }
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(50, true)]
    [InlineData(80, false)]
    [InlineData(180, false)]
    public void LiesOnlyOnWhatTurnsTowardIt(float degrees, bool lies)
    {
        BuildFloor();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        _builder.Scene.Decals.Add(Vector3.Zero, Turned(degrees), Vector3.One, red);

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle, Middle).Should().Be(lies);
    }

    [Theory]
    [InlineData(0.3f, 1)]
    [InlineData(-0.4375f, 0.5f)]
    [InlineData(0.4375f, 0.5f)]
    [InlineData(0.51f, 0)]
    public void FadesTowardTheEndsOfItsBox(float up, float share)
    {
        BuildFloor();
        MaterialHandle dark = LoadPaint("Dark", Black, "");
        _builder.Scene.Decals.Add(new Vector3(0, up, 0), Laid, Vector3.One, dark);

        uint[] pixels = _builder.Render();

        float left = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle, Middle)) / 255f;
        left.Should().BeApproximately(1 - share, 0.02f);
    }

    [Fact]
    public void TheHigherOrderLiesOnTopAndOfTwoAlikeTheLater()
    {
        BuildFloor();
        DecalInstances decals = _builder.Scene.Decals;
        int red = decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Red", RedPaint, ""));
        decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Green", GreenPaint, ""));

        uint[] alike = _builder.Render();
        decals.Order[red] = 1;
        uint[] raised = _builder.Render();
        decals.Order[red] = -1;
        uint[] lowered = _builder.Render();

        IsRed(alike, Middle, Middle).Should().BeFalse("the green was added after the red");
        IsRed(raised, Middle, Middle).Should().BeTrue();
        IsRed(lowered, Middle, Middle).Should().BeFalse();
    }

    [Fact]
    public void LiesOnlyOnWhatGoesAlongWithIt()
    {
        // A car's floor to the left of the middle and the ground to its right, and a decal over both.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int car = _builder.Place(floor, 1, new Vector3(-1, 0, 0));
        _builder.Place(floor, 2, new Vector3(1, 0, 0));
        _builder.Scene.Meshes.Carrier[car] = 7;
        int row = _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Red", RedPaint, ""));

        uint[] onTheGround = _builder.Render();
        _builder.Scene.Decals.Carrier[row] = 7;
        uint[] onTheCar = _builder.Render();

        IsRed(onTheGround, Middle - 4, Middle).Should().BeFalse("the car only drives over it");
        IsRed(onTheGround, Middle + 4, Middle).Should().BeTrue();
        IsRed(onTheCar, Middle - 4, Middle).Should().BeTrue();
        IsRed(onTheCar, Middle + 4, Middle).Should().BeFalse("the ground stays when the car drives off");
    }

    [Theory]
    [InlineData(DecalPass.MostInCluster, false)]
    [InlineData(DecalPass.MostInCluster - 1, true)]
    public void OfMoreThanAPlaceHoldsTheTopmostStay(int over, bool seen)
    {
        // Black under a pile of others so thin that they show nothing.
        BuildFloor();
        DecalInstances decals = _builder.Scene.Decals;
        for (int i = 0; i < 8; i++)
        {
            decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Dark" + i, Black, ""));
        }

        MaterialHandle thin = LoadPaint("Thin", White, "");
        for (int i = 0; i < over; i++)
        {
            int row = decals.Add(Vector3.Zero, Laid, Vector3.One, thin);
            decals.Opacity[row] = 0.001f;
            decals.Order[row] = 1;
        }

        uint[] pixels = _builder.Render();

        int light = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, Middle, Middle));
        (light < 128).Should().Be(seen);
    }

    [Fact]
    public void AFrameThatSeesNoneIsDrawnAsWithoutAny()
    {
        Renderer renderer = BuildFloor();
        renderer.DebugView = DebugView.Lit;
        uint[] without = _builder.Render();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        _builder.Scene.Decals.Add(new Vector3(20, 0, 0), Laid, Vector3.One, red);
        _builder.Scene.Decals.Add(new Vector3(0, 3, 0), Laid, Vector3.One, red);

        uint[] with = _builder.Render();

        with.Should().Equal(without);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
        renderer.Context.Statistics.Decals.Should().Be(2);
        renderer.Context.Statistics.DecalsDrawn.Should().Be(0, "one lies out of the view, and the other on nothing");
    }

    [Fact]
    public void OnlyWhatOneLiesOnTakesTheCostlierShader()
    {
        Renderer renderer = _builder.Build();
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.Place(floor, 1, new Vector3(-1.2f, 0, 0), 0.5f);
        _builder.Place(floor, 2, new Vector3(1.2f, 0, 0), 0.5f);
        _builder.Scene.Decals.Add(new Vector3(-1.2f, 0, 0), Laid, Vector3.One, LoadPaint("Red", RedPaint, ""));

        _builder.Render();

        renderer.Context.Statistics.Drawn.Should().Be(2);
        renderer.Context.Statistics.LaidDraws.Should().Be(1);
        renderer.Context.Statistics.DecalsDrawn.Should().Be(1);
    }

    [Theory]
    [InlineData(DebugView.Albedo, 0)]
    [InlineData(DebugView.Normal, 0)]
    [InlineData(DebugView.Material, 0)]
    [InlineData(DebugView.Lit, 0)]
    [InlineData(DebugView.Albedo, 40)]
    [InlineData(DebugView.Normal, 40)]
    [InlineData(DebugView.Lit, 40)]
    public void LooksAsAFloorPaintedWithItDoes(DebugView view, float slant)
    {
        // Slopes both ways, 5 cm high and seen as deep, under a picture that is no mirror of itself.
        Renderer renderer = _builder.Build();
        renderer.Anisotropy = 1;
        renderer.DebugView = view;
        renderer.Mood.SunDirection = Vector3.Normalize(new Vector3(0.4f, -1, 0.3f));
        _builder.AddPicture("Bricks.dds", 32, 32, Patches(32));
        _builder.AddRelief("Bricks.relief.dds", 32, Slopes(32));
        MaterialHandle bricks = _builder.LoadMaterial("Bricks.slmat", """
            { "parameters": { "texture": "Bricks.png", "reliefDepth": 0.05, "parallax": 1, "tint": [1, 0.8, 0.6], "specular": 0.5 } }
            """);
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { bricks });
        LookFrom(90 - slant);

        uint[] painted = _builder.Render();
        _builder.Scene.Meshes.MaterialCount[row] = 0;
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, new Vector3(2, 2, 1), bricks);
        uint[] laid = _builder.Render();

        Worst(laid, painted, slant).Should().BeLessThanOrEqualTo(4, "one reader reads both");
    }

    [Fact]
    public void AFlatOneHidesTheReliefBeneathAndThinPaintKeepsIt()
    {
        Renderer renderer = BuildRidge(0.05f, 0);
        renderer.DebugView = DebugView.Normal;
        DecalInstances decals = _builder.Scene.Decals;

        uint[] bare = _builder.Render();
        int row = decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Poster", RedPaint, ""));
        uint[] poster = _builder.Render();
        decals.Material[row] = LoadPaint("Graffiti", RedPaint, ", \"flatten\": 0");
        uint[] graffiti = _builder.Render();

        // The ridge falls at the middle: its slope tilts the normal there.
        int flat = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(bare, Middle - 6, Middle));
        int tilted = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(bare, Middle, Middle));
        tilted.Should().BeGreaterThan(flat + 20);
        RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(poster, Middle, Middle)).Should().BeCloseTo(flat, 1);
        RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(graffiti, Middle, Middle)).Should().BeCloseTo(tilted, 1);
    }

    [Fact]
    public void AStainColoursThePaintBeneath()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle floor = _builder.AddFloorMesh("Floor", new Vector4(1, 1, 0, 1));
        _builder.Place(floor, 1, Vector3.Zero);
        MaterialHandle cyan = LoadPaint("Damp", 0xFFFFFF00u, ", \"stain\": 1");
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, cyan);

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(GreenPaint, "cyan over yellow leaves the green of both");
        RendererTestsBuilder.Pixel(pixels, Middle - 12, Middle).Should().Be(0xFF00FFFFu, "beside it the floor is yellow");
    }

    [Fact]
    public void APictureWhoseColoursAreTimesTheirAlphaLooksAsOneWhoseAreNot()
    {
        // Half of the light of a red of 255 is one of 188, as a picture keeps it.
        BuildFloor();
        MaterialHandle straight = LoadPaint("Straight", 0x800000FFu, "");
        MaterialHandle times = LoadPaint("Times", 0x800000BCu, "");
        DecalInstances decals = _builder.Scene.Decals;
        int row = decals.Add(Vector3.Zero, Laid, Vector3.One, straight);

        uint expected = RendererTestsBuilder.Pixel(_builder.Render(), Middle, Middle);
        decals.Material[row] = times;
        decals.Premultiplied[row] = true;
        uint pixel = RendererTestsBuilder.Pixel(_builder.Render(), Middle, Middle);

        RendererTestsBuilder.Red(expected).Should().BeGreaterThan(250, "red over white leaves all of the red");
        RendererTestsBuilder.Red(pixel).Should().BeCloseTo(RendererTestsBuilder.Red(expected), 1);
        RendererTestsBuilder.Green(pixel).Should().Be(RendererTestsBuilder.Green(expected));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    public void NoLineShowsWhereTwoStainsMeet(float pixels)
    {
        // They meet that far right of the middle, so through a pixel there; the first of the colours keeps nearly all light back.
        BuildFloor();
        MaterialHandle rubber = LoadPaint("Rubber", 0xE0804008u, ", \"stain\": 1");
        float meet = pixels / 16;
        _builder.Scene.Decals.Add(new Vector3(meet - 0.25f, 0, 0), Laid, new Vector3(0.5f, 1, 1), rubber);
        _builder.Scene.Decals.Add(new Vector3(meet + 0.25f, 0, 0), Laid, new Vector3(0.5f, 1, 1), rubber);

        uint[] picture = _builder.Render();

        uint within = RendererTestsBuilder.Pixel(picture, Middle - 5, Middle);
        RendererTestsBuilder.Red(within).Should().BeLessThan(100);
        for (int x = Middle - 5; x < Middle + 5; x++)
        {
            uint pixel = RendererTestsBuilder.Pixel(picture, x, Middle);
            RendererTestsBuilder.Red(pixel).Should().BeCloseTo(RendererTestsBuilder.Red(within), 1);
            RendererTestsBuilder.Green(pixel).Should().BeCloseTo(RendererTestsBuilder.Green(within), 1);
            RendererTestsBuilder.Blue(pixel).Should().BeCloseTo(RendererTestsBuilder.Blue(within), 1);
        }
    }

    [Theory]
    [InlineData(1, false, true)]
    [InlineData(-1, true, false)]
    [InlineData(0, true, true)]
    public void SettlesWhereTheReliefIsLowOrHigh(int settle, bool high, bool low)
    {
        // The floor stands high to the left of its middle and low to its right.
        Renderer renderer = BuildRidge(0.05f, 0);
        renderer.DebugView = DebugView.Albedo;
        MaterialHandle moss = LoadPaint("Moss", Black, ", \"edge\": 0.02, \"settle\": " + settle);
        int row = _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, moss);
        _builder.Scene.Decals.Opacity[row] = 0.6f;

        uint[] pixels = _builder.Render();

        int left = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle - 5, Middle));
        int right = RendererTestsBuilder.Green(RendererTestsBuilder.Pixel(pixels, Middle + 5, Middle));
        (left < 128).Should().Be(high);
        (right < 128).Should().Be(low);
    }

    [Fact]
    public void WhatHidesTheFloorIsLitAsItsOwnMaterialAndAStainAsTheFloors()
    {
        Renderer renderer = BuildFloor();
        renderer.DebugView = DebugView.Material;
        MaterialHandle poster = LoadPaint("Poster", RedPaint, ", \"specular\": 1");
        MeshHandle tile = _builder.AddFloorMesh("Tile", false);
        int row = _builder.Place(tile, 2, new Vector3(1.5f, 0, 1.5f), 0.2f);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { poster });
        DecalInstances decals = _builder.Scene.Decals;
        decals.Add(new Vector3(-0.5f, 0, 0), Laid, new Vector3(0.5f, 0.5f, 1), poster);
        decals.Add(new Vector3(0, 0, 0.5f), Laid, new Vector3(0.5f, 0.5f, 1), LoadPaint("Damp", RedPaint, ", \"stain\": 1"));
        MaterialHandle puddle = LoadPaint("Puddle", RedPaint, ", \"stain\": 1, \"specular\": 1");
        decals.Add(new Vector3(0.5f, 0, 0), Laid, new Vector3(0.5f, 0.5f, 1), puddle);
        int thin = decals.Add(new Vector3(0, 0, -0.5f), Laid, new Vector3(0.5f, 0.5f, 1), poster);
        decals.Opacity[thin] = 0.3f;

        uint[] pixels = _builder.Render();

        uint floor = RendererTestsBuilder.Pixel(pixels, Middle, Middle);
        uint itsOwn = RendererTestsBuilder.Pixel(pixels, Middle + 24, Middle + 24);
        itsOwn.Should().NotBe(floor);
        RendererTestsBuilder.Pixel(pixels, Middle - 8, Middle).Should().Be(itsOwn);
        RendererTestsBuilder.Pixel(pixels, Middle, Middle + 8).Should().Be(floor, "a stain changes the colour alone");
        RendererTestsBuilder.Pixel(pixels, Middle + 8, Middle).Should().NotBe(floor, "but a wet one shines");
        RendererTestsBuilder.Pixel(pixels, Middle, Middle - 8).Should().Be(floor, "less than half of it is not enough");
    }

    [Fact]
    public void RepeatsItsPictureAsItsTilingSays()
    {
        BuildFloor();
        _builder.AddPicture("Halves.dds", 2, 1, new uint[] { RedPaint, GreenPaint });
        MaterialHandle halves = _builder.LoadMaterial("Halves.slmat", """{ "parameters": { "texture": "Halves.png" } }""");
        int row = _builder.Scene.Decals.Add(Vector3.Zero, Laid, new Vector3(2, 2, 1), halves);
        _builder.Scene.Decals.Tiling[row] = new Vector2(2, 1);

        uint[] pixels = _builder.Render();

        // A quarter of the floor, 8 pixels, to each half of the picture: their middles.
        IsRed(pixels, 20, Middle).Should().BeTrue();
        IsRed(pixels, 28, Middle).Should().BeFalse();
        IsRed(pixels, 36, Middle).Should().BeTrue();
        IsRed(pixels, 44, Middle).Should().BeFalse();
    }

    [Fact]
    public void NothingOfItsOtherSideShowsAtItsEdge()
    {
        BuildFloor();
        _builder.AddPicture("Edged.dds", 4, 1, new uint[] { GreenPaint, RedPaint, RedPaint, RedPaint });
        MaterialHandle edged = _builder.LoadMaterial("Edged.slmat", """{ "parameters": { "texture": "Edged.png" } }""");
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, edged);

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle + 7, Middle).Should().BeTrue("a poster's right edge has nothing of its left one");
        RendererTestsBuilder.Pixel(pixels, Middle - 8, Middle).Should().Be(GreenPaint);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WhereItsPictureIsEmptyTheFloorStaysAsItWasToTheBit(int parallax)
    {
        // Leaves to the left with their relief, and to the right nothing but relief.
        Renderer renderer = BuildRidge(0.05f, 0);
        renderer.DebugView = DebugView.Lit;
        uint[] without = _builder.Render();
        _builder.AddPicture("Leaves.dds", 2, 1, new uint[] { RedPaint, 0x000000FFu });
        _builder.AddRelief("Leaves.relief.dds", 32, Slopes(32));
        string json = FormattableString.Invariant($$"""{ "parameters": { "texture": "Leaves.png", "reliefDepth": 0.05, "parallax": {{parallax}} } }""");
        MaterialHandle leaves = _builder.LoadMaterial("Leaves.slmat", json);
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, new Vector3(1.5f, 1.5f, 1), leaves);

        uint[] with = _builder.Render();

        RendererTestsBuilder.Pixel(with, Middle - 10, Middle).Should().NotBe(RendererTestsBuilder.Pixel(without, Middle - 10, Middle), "leaves lie there");
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            for (int x = Middle + 7; x < RendererTestsBuilder.Size; x++)
            {
                RendererTestsBuilder.Pixel(with, x, y).Should().Be(RendererTestsBuilder.Pixel(without, x, y), "at {0}, {1}", x, y);
            }
        }
    }

    [Fact]
    public void WithoutAPictureItIsItsTint()
    {
        BuildFloor();
        MaterialHandle plain = _builder.LoadMaterial("Plain.slmat", """{ "parameters": { "tint": [1, 0, 0] } }""");
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, plain);

        uint[] pixels = _builder.Render();

        IsRed(pixels, Middle, Middle).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(1, 0)]
    public void ThinPaintLiesWhereTheViewMeetsTheRelief(int flatten, float lower)
    {
        // All of the floor's relief lies 10 cm deep, which a view from 45 degrees up sees 7 cm, or 9 pixels here, lower.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        _builder.AddPicture("Dark.dds", 1, 1, new uint[] { Black });
        byte[] deep = new byte[32 * 32];
        _builder.AddRelief("Dark.relief.dds", 32, deep);
        MaterialHandle dark = _builder.LoadMaterial("Dark.slmat", """
            { "parameters": { "texture": "Dark.png", "reliefDepth": 0.1, "parallax": 1 } }
            """);
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { dark });
        MaterialHandle line = LoadPaint("Line", White, ", \"flatten\": " + flatten);
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, new Vector3(1, 0.03f, 1), line);
        _builder.Lens = CameraProjection.Orthographic(0.5f, 0.1f, 50);
        LookFrom(45);

        uint[] pixels = _builder.Render();

        FindLine(pixels).Should().BeApproximately(Middle + lower, 1);
    }

    [Fact]
    public void LiesOnGlassAsPaint()
    {
        Renderer renderer = BuildFloor();
        renderer.DebugView = DebugView.Lit;
        MeshHandle pane = _builder.AddFloorMesh("Pane", false);
        int row = _builder.Place(pane, 2, new Vector3(0, 2, 0), 0.5f);
        MaterialHandle bottle = _builder.Resources.Load<Material>("Engine/Rendering/Materials/Bottle.slmat").Handle;
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { bottle });

        uint[] clear = _builder.Render();
        int laidBefore = renderer.Context.Statistics.LaidDraws;
        _builder.Scene.Decals.Add(new Vector3(0, 2, 0), Laid, new Vector3(0.5f, 0.5f, 1), LoadPaint("Red", RedPaint, ""));
        uint[] signed = _builder.Render();

        uint through = RendererTestsBuilder.Pixel(clear, Middle, Middle);
        uint sign = RendererTestsBuilder.Pixel(signed, Middle, Middle);
        RendererTestsBuilder.Green(through).Should().BeGreaterThan(RendererTestsBuilder.Red(through), "it is green glass");
        RendererTestsBuilder.Red(sign).Should().BeGreaterThan(RendererTestsBuilder.Green(sign) + 60, "red paint hides what is behind it");
        RendererTestsBuilder.Pixel(signed, Middle + 6, Middle).Should().Be(RendererTestsBuilder.Pixel(clear, Middle + 6, Middle), "beside the sign the glass is clear");
        laidBefore.Should().Be(0);
        renderer.Context.Statistics.LaidDraws.Should().Be(1);
    }

    [Fact]
    public void LeavesTheCopiesOfABatchAlone()
    {
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        _builder.AddBatch(floor, 1, 1, new Vector3[] { Vector3.Zero });
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Red", RedPaint, ""));

        uint[] pixels = _builder.Render();

        RendererTestsBuilder.Pixel(pixels, Middle, Middle).Should().Be(White, "plants stand among the puddles and take nothing of them");
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Fact]
    public void AreOffWhereTheRendererSaysSo()
    {
        Renderer renderer = BuildFloor();
        uint[] without = _builder.Render();
        _builder.Scene.Decals.Add(Vector3.Zero, Laid, Vector3.One, LoadPaint("Red", RedPaint, ""));

        uint[] with = _builder.Render();
        renderer.Decals = false;
        uint[] off = _builder.Render();

        with.Should().NotEqual(without);
        off.Should().Equal(without);
        renderer.Context.Statistics.LaidDraws.Should().Be(0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryPlaceTheyLieOnShowsThem(bool perspective)
    {
        // Forty laid down at random, seen at a slant, against what the boxes themselves say of each pixel's place.
        Renderer renderer = _builder.Build();
        renderer.DebugView = DebugView.Albedo;
        MeshHandle tile = _builder.AddFloorMesh("Tile", false);
        for (int i = 0; i < 100; i++)
        {
            _builder.Place(tile, i + 1, new Vector3((i % 10 * 2) - 9, 0, (i / 10 * 2) - 9));
        }

        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        Random random = new Random(3);
        DecalInstances decals = _builder.Scene.Decals;
        for (int i = 0; i < 40; i++)
        {
            Vector3 place = new Vector3((random.NextSingle() * 18) - 9, (random.NextSingle() * 0.4f) - 0.2f, (random.NextSingle() * 18) - 9);
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, random.NextSingle() * 7);
            Vector3 size = new Vector3(1 + (random.NextSingle() * 2), 1 + (random.NextSingle() * 2), 1);
            decals.Add(place, spin * Turned((random.NextSingle() * 60) - 30), size, red);
        }

        _builder.Lens = CameraProjection.Orthographic(14, 0.1f, 50);
        if (perspective)
        {
            _builder.Lens = CameraProjection.Perspective(60, 0.1f, 50);
        }

        LookFrom(40);

        uint[] pixels = _builder.Render();

        int redPlaces = 0;
        CameraView view = renderer.Context.View;
        Matrix4x4.Invert(view.ViewProjection, out Matrix4x4 back);
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            for (int x = 0; x < RendererTestsBuilder.Size; x++)
            {
                if (!TryFindGround(back, x, y, out Vector3 ground) || !TryFindGround(back, x, y + 1, out Vector3 below))
                {
                    continue;
                }

                // A pixel by an edge is a mix of both sides, and one far away reaches far over the ground.
                float reach = 0.1f + Vector3.Distance(ground, below);
                float within = float.MinValue;
                for (int row = 0; row < decals.Count; row++)
                {
                    within = Math.Max(within, WithinBox(decals, row, ground));
                }

                if (within > reach)
                {
                    redPlaces++;
                    IsRed(pixels, x, y).Should().BeTrue("a decal lies at {0}, {1}", x, y);
                }
                else if (within < -reach)
                {
                    IsRed(pixels, x, y).Should().BeFalse("none lies at {0}, {1}", x, y);
                }
            }
        }

        redPlaces.Should().BeGreaterThan(200);
        renderer.Context.Statistics.DecalsDrawn.Should().BeInRange(20, 40);
    }

    [Fact]
    public void AFrameAllocatesNothing()
    {
        BuildFloor();
        MaterialHandle red = LoadPaint("Red", RedPaint, "");
        for (int i = 0; i < 100; i++)
        {
            int row = _builder.Scene.Decals.Add(new Vector3((i % 10 * 0.2f) - 1, 0, (i / 10 * 0.2f) - 1), Laid, Vector3.One, red);
            _builder.Scene.Decals.Order[row] = i % 7;
        }

        _builder.RenderFrames(3);

        long bytes = _builder.MeasureRender();

        bytes.Should().Be(0);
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
    private Renderer BuildRidge(float depth, float parallax)
    {
        Renderer renderer = _builder.Build();
        _builder.AddPicture("Ridge.dds", 1, 1, new uint[] { White });
        byte[] heights = new byte[32 * 32];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            heights[texel] = texel % 32 < 16 ? (byte)255 : (byte)0;
        }

        _builder.AddRelief("Ridge.relief.dds", 32, heights);
        string json = FormattableString.Invariant($$"""{ "parameters": { "texture": "Ridge.png", "reliefDepth": {{depth}}, "parallax": {{parallax}} } }""");
        MaterialHandle ridge = _builder.LoadMaterial("Ridge.slmat", json);
        MeshHandle floor = _builder.AddFloorMesh("Floor", false);
        int row = _builder.Place(floor, 1, Vector3.Zero);
        _builder.Scene.Meshes.SetMaterials(row, new MaterialHandle[] { ridge });
        return renderer;
    }

    /// <summary>A material of one colour, with more parameters after its picture.</summary>
    private MaterialHandle LoadPaint(string name, uint color, string more)
    {
        _builder.AddPicture(name + ".dds", 1, 1, new uint[] { color });
        return _builder.LoadMaterial(name + ".slmat", "{ \"parameters\": { \"texture\": \"" + name + ".png\"" + more + " } }");
    }

    /// <summary>A decal's turn that shines down on the floor, its picture upright to the view, tipped that many degrees over toward +Z.</summary>
    private static Quaternion Turned(float degrees)
    {
        return Quaternion.CreateFromAxisAngle(Vector3.UnitX, (degrees - 90) * MathF.PI / 180);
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

    /// <summary>Where the floor's plane is seen by a pixel's middle, if it is within the tiles and their edge is not near.</summary>
    private static bool TryFindGround(in Matrix4x4 back, int x, int y, out Vector3 ground)
    {
        float across = ((x + 0.5f) / Middle) - 1;
        float up = 1 - ((y + 0.5f) / Middle);
        Vector4 near = Vector4.Transform(new Vector4(across, up, 0, 1), back);
        Vector4 far = Vector4.Transform(new Vector4(across, up, 1, 1), back);
        Vector3 from = near.AsVector3() / near.W;
        Vector3 to = far.AsVector3() / far.W;
        ground = Vector3.Lerp(from, to, from.Y / (from.Y - to.Y));
        return from.Y > 0 && to.Y < 0 && Math.Abs(ground.X) < 9.5f && Math.Abs(ground.Z) < 9.5f;
    }

    /// <summary>How far a place lies within a decal's box, in metres to its nearest side, less than nothing outside.</summary>
    private static float WithinBox(DecalInstances decals, int row, Vector3 place)
    {
        Vector3 middle = new Vector3(decals.X[row], decals.Y[row], decals.Z[row]);
        Vector3 local = Vector3.Transform(place - middle, Quaternion.Conjugate(decals.Rotation[row]));
        Vector3 room = (decals.Size[row] / 2) - Vector3.Abs(local);

        // A box fades over the last eighth of its depth, and what is half gone is red no more.
        float ends = room.Z - (decals.Size[row].Z / 16);
        return Math.Min(Math.Min(room.X, room.Y), ends * 2);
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

    /// <summary>The middle of the bright rows of the picture's middle column.</summary>
    private static float FindLine(uint[] pixels)
    {
        float sum = 0;
        float rows = 0;
        for (int y = 0; y < RendererTestsBuilder.Size; y++)
        {
            float light = RendererTestsBuilder.Red(RendererTestsBuilder.Pixel(pixels, Middle, y)) / 255f;
            sum += light * (y + 0.5f);
            rows += light;
        }

        rows.Should().BeGreaterThan(1, "the line is in the picture");
        return sum / rows;
    }

    /// <summary>Four soft patches of different colours, so that a picture turned or mirrored is not the same.</summary>
    private static uint[] Patches(int size)
    {
        uint[] colors = new uint[size * size];
        for (int texel = 0; texel < colors.Length; texel++)
        {
            uint across = (uint)(texel % size * 255 / (size - 1));
            uint down = (uint)(texel / size * 255 / (size - 1));
            colors[texel] = Black | across | (down << 8) | (128u << 16);
        }

        return colors;
    }

    /// <summary>A slow hill nearer to one corner than to the others.</summary>
    private static byte[] Slopes(int size)
    {
        byte[] heights = new byte[size * size];
        for (int texel = 0; texel < heights.Length; texel++)
        {
            float across = ((texel % size) + 0.5f) / size;
            float down = ((texel / size) + 0.5f) / size;
            float height = MathF.Sin(across * MathF.PI) * MathF.Sin(down * MathF.PI) * (1.2f - across) * (0.4f + (0.6f * down));
            heights[texel] = (byte)(height * 255);
        }

        return heights;
    }
}
