using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Terrain.Tests.Ground;

/// <summary>Grounds written to files and read back, by the table and by a scene's <c>terrain</c> row.</summary>
public sealed class TerrainFilesTests : IDisposable
{
    private const string Head = "Scenes/Hill.slterrain";
    private const string Row = "{ \"id\": \"0000000000000007\", \"name\": \"Land\", \"transform\": { \"position\": [4, 1, 0] }, \"terrain\": { \"file\": \"Scenes/Hill.slterrain\" } }";

    private const string PlainHead = """
        // A hill.
        { "version": 1, "cell": 0.5, "tiles": [2, 2], "layers": [ { "name": "Grass", "surface": "Surface.Grass", "color": [0.2, 0.3, 0.1] }, { "name": "Dirt" } ] }
        """;

    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();
    private readonly TerrainTableTestsBuilder _reader = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
        _reader.Dispose();
    }

    [Fact]
    public void AGroundIsReadAsItWasWritten()
    {
        TerrainTable written = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => MathF.Sin(x) * z);
        _builder.Paint(70, 3, 1, 2, 77);
        _builder.CutCell(100, 9);
        written.Tone[5] = 0x7F102030;
        written.MarkChanged(5, 0, 5, 0, TerrainDataType.Tone);
        written.Save(_builder.Game.Engine.Resources, Head);

        TerrainTable read = Read();

        _reader.Warnings().Should().BeEmpty();
        read.BaseHeights.SequenceEqual(written.BaseHeights).Should().BeTrue();
        read.BaseControl.SequenceEqual(written.BaseControl).Should().BeTrue();
        read.Tone.SequenceEqual(written.Tone).Should().BeTrue();
        read.BaseCells.SequenceEqual(written.BaseCells).Should().BeTrue();
        read.Layers.SequenceEqual(written.Layers).Should().BeTrue();
        read.Origin.Should().Be(new Vector3(4, 1, 0));
        read.Path.Should().Be(Head);
        float height;
        read.TryGetHeight(4 + 11, 7, out height).Should().BeTrue();
        height.Should().BeApproximately(1 + (MathF.Sin(11) * 7), 1e-4f);
    }

    [Fact]
    public void OnlyWhatDiffersFromAFlatGroundHasFiles()
    {
        TerrainTable table = _builder.WithTiles(2, 2).Build();
        table.BaseHeights[(3 * table.SamplesX) + 70] = 2;
        table.MarkChanged(70, 3, 70, 3, TerrainDataType.Heights);

        table.Save(_builder.Game.Engine.Resources, Head);

        Tiles().Should().Equal("Scenes/Hill.tiles/x01z00.sltile");
        Bytes("Scenes/Hill.tiles/x01z00.sltile").Length.Should().Be(16912);
        table.BaseHeights.Clear();
        table.MarkChanged(70, 3, 70, 3, TerrainDataType.Heights);
        table.Save(_builder.Game.Engine.Resources, Head);
        Tiles().Should().BeEmpty();
    }

    [Fact]
    public void ASampleOnAnEdgeIsWrittenInBothItsTiles()
    {
        TerrainTable table = _builder.WithTiles(2, 1).Build();
        table.Save(_builder.Game.Engine.Resources, Head);
        (table.Waiting[0] & TileFlags.Unsaved).Should().Be(TileFlags.None);
        table.BaseHeights[(3 * table.SamplesX) + 64] = 2;
        table.MarkChanged(64, 3, 64, 3, TerrainDataType.Heights);
        (table.Waiting[0] & TileFlags.Unsaved).Should().Be(TileFlags.Unsaved);
        (table.Waiting[1] & TileFlags.Unsaved).Should().Be(TileFlags.Unsaved);

        table.Save(_builder.Game.Engine.Resources, Head);

        ReadOnlySpan<float> west = MemoryMarshal.Cast<byte, float>(Bytes("Scenes/Hill.tiles/x00z00.sltile").AsSpan(12));
        ReadOnlySpan<float> east = MemoryMarshal.Cast<byte, float>(Bytes("Scenes/Hill.tiles/x01z00.sltile").AsSpan(12));
        west[(3 * 65) + 64].Should().Be(2);
        east[3 * 65].Should().Be(2);
    }

    [Fact]
    public void AnUntouchedGroundIsNotWrittenAgain()
    {
        TerrainTable table = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => x);
        table.Save(_builder.Game.Engine.Resources, Head);
        List<string> written = new List<string>();
        _builder.Game.Engine.Resources.DeliverChanges();
        _builder.Game.Engine.Resources.Changed += written.Add;

        table.Save(_builder.Game.Engine.Resources, Head);
        _builder.Game.Engine.Resources.DeliverChanges();

        written.Should().BeEmpty();
    }

    [Fact]
    public void AnEditorIsGivenEachFileThatChangedOnceAndAFlatTileAsAnEmptyOneThatReadsAsFlat()
    {
        TerrainTable table = _builder.WithTiles(2, 1).Build();
        table.Save(_builder.Game.Engine.Resources, Head);
        table.BaseHeights[5] = 2;
        table.MarkChanged(5, 0, 5, 0, TerrainDataType.Heights);
        string path;
        byte[] contents;

        table.TryTakeUnsaved(Head, out path, out contents).Should().BeTrue();
        path.Should().Be("Scenes/Hill.tiles/x00z00.sltile");
        contents.Length.Should().Be(16912);
        table.TryTakeUnsaved(Head, out path, out contents).Should().BeFalse();
        table.BaseHeights[5] = 0;
        table.MarkChanged(5, 0, 5, 0, TerrainDataType.Heights);
        table.TryTakeUnsaved(Head, out path, out contents).Should().BeTrue();
        contents.Should().BeEmpty();
        _builder.Files.Add("Scenes/Hill.tiles/x07z00.sltile", contents);

        TerrainTable read = Read();

        _reader.Warnings().Should().BeEmpty();
        read.BaseHeights.ContainsAnyExcept(0f).Should().BeFalse();
    }

    [Fact]
    public void ASmallerGroundLeavesNoFilesBehind()
    {
        TerrainTable table = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => 3);
        table.Save(_builder.Game.Engine.Resources, Head);
        Tiles().Length.Should().Be(2);

        table.Resize(1, 1, 0, 0);
        table.Save(_builder.Game.Engine.Resources, Head);

        Tiles().Should().Equal("Scenes/Hill.tiles/x00z00.sltile");
    }

    [Fact]
    public void AHeadChangedByAnotherHandMakesTheGroundAnewAndOneSavedDoesNot()
    {
        TerrainTable table = _builder.WithScene(Row).WithFiles(Head, PlainHead).Build();
        int generation = table.Generation;
        table.SetLayers(table.Layers);
        table.Save(_builder.Game.Engine.Resources, Head);
        _builder.Run(1);
        table.Generation.Should().Be(generation);

        _builder.Files.Change(Head, PlainHead.Replace("[2, 2]", "[3, 1]", StringComparison.Ordinal));
        _builder.Run(1);

        table.SamplesX.Should().Be(193);
        table.SamplesZ.Should().Be(65);
    }

    [Theory]
    [InlineData("cut", "ends before")]
    [InlineData("mark", "is not a ground's tile")]
    [InlineData("long", "more than a tile")]
    [InlineData("height", "one of its heights")]
    [InlineData("layer", "past the sixteenth")]
    public void ADamagedTileIsToldByNameAndStaysFlat(string damage, string told)
    {
        TerrainTable written = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => 3);
        _builder.Paint(70, 3, 1, 2, 77);
        written.Save(_builder.Game.Engine.Resources, Head);
        string path = "Scenes/Hill.tiles/x01z00.sltile";
        byte[] bytes = Bytes(path);
        switch (damage)
        {
            case "cut":
                bytes = bytes[..5000];
                break;
            case "mark":
                bytes[0]++;
                break;
            case "long":
                bytes = [.. bytes, 1, 2, 3];
                break;
            case "height":
                MemoryMarshal.Cast<byte, float>(bytes.AsSpan())[3 + 900] = float.NaN;
                break;
            case "layer":
                MemoryMarshal.Cast<byte, uint>(bytes.AsSpan())[3 + (65 * 65) + 7] = 200;
                break;
        }

        _builder.Files.Add(path, bytes);
        TerrainTable read = Read();

        _reader.Warnings().Should().Contain(path).And.Contain(told);
        float height;
        read.TryGetHeight(4 + 50, 5, out height).Should().BeTrue();
        height.Should().Be(1);
        read.TryGetHeight(4 + 20, 5, out height).Should().BeTrue();
        height.Should().Be(4);
    }

    [Fact]
    public void TilesThatDoNotFitTheirGroundAreTold()
    {
        TerrainTable written = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => 3);
        written.Save(_builder.Game.Engine.Resources, Head);
        byte[] bytes = Bytes("Scenes/Hill.tiles/x01z00.sltile");
        _builder.Files.Add("Scenes/Hill.tiles/x05z00.sltile", bytes);
        _builder.Files.Add("Scenes/Hill.tiles/other.sltile", bytes);
        MemoryMarshal.Cast<byte, float>(bytes.AsSpan())[3] = 3.5f;
        _builder.Files.Add("Scenes/Hill.tiles/x01z00.sltile", bytes);

        Read();

        string told = _reader.Warnings();
        told.Should().Contain("x05z00.sltile lies outside a ground of 2 by 1 tiles");
        told.Should().Contain("other.sltile is no tile's name");
        told.Should().Contain("x01z00.sltile differs from the tile west of it").And.Contain("0.5 m");
    }

    [Theory]
    [InlineData("\"cell\": 0.5", "\"cell\": 0.7", "cell")]
    [InlineData("\"cell\": 0.5", "\"cell\": \"x\"", "cell")]
    [InlineData("[2, 2]", "[2.5, 99]", "tiles")]
    [InlineData("[2, 2]", "[2]", "tiles")]
    [InlineData("\"Surface.Grass\"", "\"Surface.Cheese\"", "surface")]
    [InlineData("[0.2, 0.3, 0.1]", "[0.2, 7, 0.1]", "color")]
    [InlineData("{ \"name\": \"Dirt\" }", "{ }", "name")]
    [InlineData("{ \"name\": \"Dirt\" }", "7", "layer 1")]
    [InlineData("\"Dirt\"", "\"Grass\"", "too")]
    [InlineData("\"version\"", "\"verzion\"", "verzion")]
    public void AWrongValueOfTheHeadIsToldAndTheGroundStands(string right, string wrong, string told)
    {
        string head = PlainHead.Replace(right, wrong, StringComparison.Ordinal);

        TerrainTable table = _builder.WithScene(Row).WithFiles(Head, head).Build();

        _builder.Warnings().Should().Contain(Head).And.Contain(told);
        table.HasGround.Should().BeTrue();
        table.LayerNames.Length.Should().Be(2);
    }

    [Theory]
    [InlineData("{ \"version\": 2 }", "version")]
    [InlineData("{ \"version\": ", "can't be read")]
    [InlineData(null, "can't be found")]
    public void AHeadThatCannotBeReadIsToldAndGivesNoGround(string? head, string told)
    {
        _builder.WithScene(Row);
        if (head is not null)
        {
            _builder.WithFiles(Head, head);
        }

        TerrainTable table = _builder.Build();

        _builder.Warnings().Should().Contain(Head).And.Contain(told).And.Contain("Land");
        table.HasGround.Should().BeFalse();
    }

    [Fact]
    public void ASecondGroundIsToldAndLeftOut()
    {
        string second = Row.Replace("0007", "0008", StringComparison.Ordinal).Replace("Land", "Sea", StringComparison.Ordinal);

        TerrainTable table = _builder.WithScene(Row + ", " + second).WithFiles(Head, PlainHead).Build();

        _builder.Warnings().Should().Contain("Sea").And.Contain("there is a ground already");
        table.Ground.Should().Be(_builder.Game.Names.Find(new EntityId(7)));
    }

    [Fact]
    public void ASceneLoadedOverAnotherBringsItsOwnGround()
    {
        TerrainTable table = _builder.WithScene(Row).WithFiles(Head, PlainHead).Build();
        _builder.Files.Add("Other.slscene", "{ \"entities\": [ " + Row + " ] }");

        _builder.Game.Scenes.Travel("Other.slscene", default);
        _builder.Run(3);

        _builder.Warnings().Should().BeEmpty();
        table.HasGround.Should().BeTrue();
        table.Ground.Should().Be(_builder.Game.Names.Find(new EntityId(7)));
    }

    [Fact]
    public void TheContentCheckTellsWhatIsWrongWithAGround()
    {
        _builder.WithFiles(Head, PlainHead.Replace("[2, 2]", "[2, 40]", StringComparison.Ordinal)).Build();

        _builder.Extension.Check(_builder.Game, Head).Should().BeTrue();
        _builder.Extension.Check(_builder.Game, "Scenes/Hill.slscene").Should().BeFalse();

        _builder.Warnings().Should().Contain(Head).And.Contain("tiles");
    }

    [Theory]
    [InlineData("""{ "parent": "Extensions/Terrain/Masters/Ground.slmaster", "parameters": { "layer0": "A.png" } }""", "layer Dirt")]
    [InlineData("""{ "parent": "Extensions/Terrain/Materials/Ground.slmat", "parameters": { "texture": "A.png" } }""", "texture")]
    [InlineData("""{ "parent": "Engine/Rendering/Masters/Painted.slmaster" }""", "Ground.slmaster")]
    [InlineData("""{ }""", "Ground.slmaster")]
    [InlineData("""{ "parent": "Materials/Hill.slmat" }""", "come back")]
    [InlineData("""not a material""", "can't be read")]
    public void TheContentCheckTellsWhatIsWrongWithAGroundsMaterial(string material, string told)
    {
        string head = PlainHead.Replace("\"cell\"", "\"material\": \"Materials/Hill.slmat\", \"cell\"", StringComparison.Ordinal);
        _builder.WithFiles(Head, head).WithFiles("Materials/Hill.slmat", material).Build();

        _builder.Extension.Check(_builder.Game, Head);

        _builder.Warnings().Should().Contain(Head).And.Contain(told);
        _builder.Warnings().Should().NotContain("\n", "one thing is wrong");
    }

    [Fact]
    public void AMaterialWhoseParentPaintsEveryLayerIsRight()
    {
        string head = PlainHead.Replace("\"cell\"", "\"material\": \"Materials/Hill.slmat\", \"cell\"", StringComparison.Ordinal);
        const string Material = """{ "parent": "Extensions/Terrain/Materials/Ground.slmat", "parameters": { "scale0": 6 } }""";
        _builder.WithFiles(Head, head).WithFiles("Materials/Hill.slmat", Material).Build();

        _builder.Extension.Check(_builder.Game, Head);

        _builder.Warnings().Should().BeEmpty();
    }

    [Fact]
    public void AWholeGroundOfFilesIsReadWithinASecond()
    {
        TerrainTable written = _builder.WithTiles(16, 16).Build();
        _builder.Shape((x, z) => MathF.Sin(x) + z);
        written.BaseControl.Fill(0x00400201);
        written.Tone.Fill(0x10203040);
        written.MarkChanged(0, 0, written.SamplesX - 1, written.SamplesZ - 1, TerrainDataType.Control);
        written.Save(_builder.Game.Engine.Resources, Head);

        Stopwatch watch = Stopwatch.StartNew();
        List<string> problems = new List<string>();
        TerrainFiles.Load(_builder.Game.Engine.Resources, Head, _builder.Game.Tags, problems);

        TestContext.Current.SendDiagnosticMessage("256 tiles of a ground read in " + watch.Elapsed.TotalMilliseconds + " ms.");
        problems.Should().BeEmpty();
        watch.Elapsed.TotalSeconds.Should().BeLessThan(1);
    }

    private TerrainTable Read()
    {
        foreach (string path in _builder.Game.Engine.Resources.List("Scenes"))
        {
            _reader.Files.Add(path, _builder.Game.Engine.Resources.ReadBytes(path));
        }

        return _reader.WithScene(Row).Build();
    }

    private string[] Tiles()
    {
        return _builder.Game.Engine.Resources.List("Scenes/Hill.tiles");
    }

    private byte[] Bytes(string path)
    {
        return _builder.Game.Engine.Resources.ReadBytes(path);
    }
}
