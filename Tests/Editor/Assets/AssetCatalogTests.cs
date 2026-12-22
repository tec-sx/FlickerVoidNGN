namespace Straylight.Editor.Assets.Tests;

public sealed class AssetCatalogTests : IDisposable
{
    private readonly AssetCatalogTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Theory]
    [InlineData("Scenes/Room.slscene", "Scene")]
    [InlineData("Room.glb", "Model")]
    [InlineData("Paint/Wall.slmat", "Material")]
    [InlineData("Paper.png", "Texture")]
    [InlineData("Wall.reb", "Texture")]
    [InlineData("Mesh.hlsl", "Shader")]
    [InlineData("Mesh.slshader", "Shader")]
    [InlineData("Moods/Night.slmood", "Mood")]
    [InlineData("Characters/Fox.slcharacter", "Character")]
    [InlineData("Notes.txt", "Other")]
    public void TellsTheTypeOfAnAssetFromItsName(string path, string type)
    {
        AssetCatalog catalog = _builder.WithFile(path).Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, type: null, text: "");

        assets.Should().ContainSingle().Which.Type.Name.Should().Be(type);
    }

    [Fact]
    public void TellsAnAmbienceFromMusicByItsTempoOfNone()
    {
        AssetCatalog catalog = _builder
            .WithFile("Music/Street.slmusic", """{ "tempo": 96, "layers": [] }""")
            .WithFile("Music/Bed.slmusic", """
                // The street's bed, with a comment as content files may have.
                { "layers": [], "tempo": 0, }
                """)
            .WithFile("Music/Plain.slmusic", "{}")
            .Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, type: null, text: "");

        assets.Should().ContainSingle(entry => entry.Name == "Bed").Which.Type.Should().BeSameAs(AssetTypes.Ambience);
        assets.Should().ContainSingle(entry => entry.Name == "Street").Which.Type.Should().BeSameAs(AssetTypes.Music);
        assets.Should().ContainSingle(entry => entry.Name == "Plain").Which.Type.Should().BeSameAs(AssetTypes.Music, "a tempo left out is the default, a grid");
    }

    [Theory]
    [InlineData("Paper.png", true)]
    [InlineData("Brick.jpg", true)]
    [InlineData("Light/Day.slenv", true)]
    [InlineData("Stone.slmat", true)]
    [InlineData("Fox.glb", true)]
    [InlineData("Wall.reb", false)]
    [InlineData("Rooms/Room.slscene", false)]
    public void AnImageTheBrowserCanDrawIsItsTilesThumbnail(string path, bool drawn)
    {
        AssetCatalog catalog = _builder.WithFile(path).Build();

        AssetEntry entry = catalog.Find("", recursive: true, type: null, text: "").Single();

        if (drawn)
        {
            string full = catalog.GetFullPath(path);
            entry.Thumbnail.Should().Be(full);
        }
        else
        {
            entry.Thumbnail.Should().BeNull();
        }
    }

    [Fact]
    public void KeepsTheSettingsOfAnImageAndAModelWithThemButNeverListsThem()
    {
        AssetCatalog catalog = _builder.WithFile("Paper.png").WithFile("Paper.png.sltexture").WithFile("Fox.glb").WithFile("Fox.glb.slimport").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, type: null, text: "");

        assets.Select(static asset => asset.Path).Should().Equal("Fox.glb", "Paper.png");
        assets.Should().AllSatisfy(static asset => asset.Owned.Should().BeEmpty());
        assets.Should().AllSatisfy(static asset => asset.IsGrouped.Should().BeFalse("a file whose only companion is its settings shows alone"));
        assets[0].Settings.Select(static settings => settings.Path).Should().Equal("Fox.glb.slimport");
        assets[1].Settings.Select(static settings => settings.Path).Should().Equal("Paper.png.sltexture");
    }

    [Fact]
    public void GroupsTheFilesNamedAfterACreationUnderIt()
    {
        AssetCatalog catalog = _builder.WithFile("Van.slcharacter").WithFile("Van.blend").WithFile("Van.png").WithFile("Van.png.sltexture")
            .WithFile("Vandal.slscene").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: false, type: null, text: "");

        assets.Select(static asset => asset.Path).Should().Equal("Van.slcharacter", "Vandal.slscene");
        AssetEntry van = assets[0];
        van.Owned.Select(static owned => owned.Path).Should().Equal("Van.blend", "Van.png");
        van.Settings.Select(static settings => settings.Path).Should().Equal("Van.png.sltexture");
        van.Owned.Should().AllSatisfy(static owned => owned.Owner.Should().Be("Van.slcharacter"));
        van.Owned[0].Name.Should().Be("Van");
        van.Owned[0].Label.Should().Be("Van.blend");
        van.IsGrouped.Should().BeTrue();
        assets[1].IsGrouped.Should().BeFalse();
    }

    [Fact]
    public void ListsAnOwnedFileOfTheFilteredTypeOnItsOwn()
    {
        AssetCatalog catalog = _builder.WithFile("Van.slcharacter").WithFile("Van.png").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, AssetTypes.Texture, text: "");

        AssetEntry image = assets.Should().ContainSingle().Which;
        image.Path.Should().Be("Van.png");
        image.Owner.Should().Be("Van.slcharacter");
    }

    [Fact]
    public void ListsAFoldersOwnAssetsSortedByName()
    {
        AssetCatalog catalog = _builder.WithFile("Scenes/b.slscene").WithFile("Scenes/A.slscene").WithFile("Scenes/Old/C.slscene").WithFile("Room.glb").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("Scenes", recursive: false, type: null, text: "");

        assets.Select(static asset => asset.Path).Should().Equal("Scenes/A.slscene", "Scenes/b.slscene");
        assets[0].Name.Should().Be("A");
    }

    [Fact]
    public void FiltersByKindAndTextBelowTheFolder()
    {
        AssetCatalog catalog = _builder.WithFile("Scenes/Room.slscene").WithFile("Scenes/Old/Hall.slscene").WithFile("Hall.glb").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, AssetTypes.Scene, text: "hall");

        assets.Select(static asset => asset.Path).Should().Equal("Scenes/Old/Hall.slscene");
    }

    [Fact]
    public void ListsFoldersAsATreeWithoutHiddenOnes()
    {
        AssetCatalog catalog = _builder.WithFile("Scenes/Old/C.slscene").WithFile("Moods/Day.slmood").WithFile(".schemas/scene.schema.json").Build();

        AssetFolder root = catalog.GetFolders();

        root.Children.Select(static folder => folder.Name).Should().Equal("Moods", "Scenes");
        root.Children[1].Children.Should().ContainSingle().Which.Path.Should().Be("Scenes/Old");
    }

    [Fact]
    public void SkipsHiddenFiles()
    {
        AssetCatalog catalog = _builder.WithFile(".build-cache.json").WithFile(".schemas/scene.schema.json").WithFile("Room.glb").Build();

        IReadOnlyList<AssetEntry> assets = catalog.Find("", recursive: true, type: null, text: "");

        assets.Select(static asset => asset.Path).Should().Equal("Room.glb");
    }
}
