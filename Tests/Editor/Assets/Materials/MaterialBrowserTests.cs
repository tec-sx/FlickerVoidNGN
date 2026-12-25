using Straylight.Editor.Assets.Materials;

namespace Straylight.Editor.Assets.Tests.Materials;

public sealed class MaterialBrowserTests : IDisposable
{
    private readonly MaterialBrowserTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ListsTheMaterialFilesInTheContentFolderByPath()
    {
        _builder.WithFile("Walls/Plaster.slmat").WithFile("Brick.slmat").WithFile("Room.slscene");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<string> materials = browser.Find("");

        materials.Should().Equal("Brick.slmat", "Walls/Plaster.slmat");
    }

    [Fact]
    public void FindsMaterialsWhosePathHoldsTheSearchText()
    {
        _builder.WithFile("Walls/Plaster.slmat").WithFile("Brick.slmat");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<string> materials = browser.Find("wall");

        materials.Should().Equal("Walls/Plaster.slmat");
    }

    [Fact]
    public void CreatesAnEmptyMaterialUnderAFreeName()
    {
        _builder.WithFile("New Material.slmat");
        MaterialBrowser browser = _builder.Build();

        string created = browser.Create("New Material");

        created.Should().Be("New Material 2.slmat");
        string text = File.ReadAllText(Path.Combine(_builder.Folder, created));
        text.Should().Contain("parameters");
    }

    [Fact]
    public void ArrangesTheMaterialsUnderTheMastersAndMaterialsTheyAreInstancesOf()
    {
        _builder
            .WithFile("Brick.slmat", """{ "parent": "Masters/Surface.slmaster" }""")
            .WithFile("Red Brick.slmat", """{ "parent": "Brick.slmat" }""")
            .WithFile("Concrete.slmat", """{ "parent": "Masters/Surface.slmaster" }""")
            .WithFile("Plain.slmat");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<MaterialTreeNode> tree = browser.FindTree("");

        tree.Select(node => node.Path).Should().Equal("Masters/Surface.slmaster", "Plain.slmat");
        MaterialTreeNode master = tree[0];
        master.IsMaster.Should().BeTrue();
        master.Children.Select(node => node.Path).Should().Equal("Brick.slmat", "Concrete.slmat");
        master.Children[0].Children.Select(node => node.Name).Should().Equal("Red Brick");
    }

    [Fact]
    public void ListsTheMastersOfTheContentWithoutInstancesToo()
    {
        _builder.WithFile("Engine/Rendering/Masters/Painted.slmaster", """{ "parameters": [] }""");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<MaterialTreeNode> tree = browser.FindTree("");

        tree.Should().ContainSingle().Which.Should().Match<MaterialTreeNode>(node => node.IsMaster && node.Children.Count == 0);
    }

    [Fact]
    public void KeepsTheParentsOfAMatchInTheTree()
    {
        _builder
            .WithFile("Brick.slmat", """{ "parent": "Masters/Surface.slmaster" }""")
            .WithFile("Red Brick.slmat", """{ "parent": "Brick.slmat" }""")
            .WithFile("Concrete.slmat", """{ "parent": "Masters/Surface.slmaster" }""");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<MaterialTreeNode> tree = browser.FindTree("red");

        tree.Should().ContainSingle().Which.Children.Should().ContainSingle().Which.Children.Should().ContainSingle().Which.Path.Should().Be("Red Brick.slmat");
    }

    [Fact]
    public void ShowsAMaterialWhoseFileCantBeReadAtTheTop()
    {
        _builder.WithFile("Broken.slmat", "not json");
        MaterialBrowser browser = _builder.Build();

        IReadOnlyList<MaterialTreeNode> tree = browser.FindTree("");

        tree.Should().ContainSingle().Which.Path.Should().Be("Broken.slmat");
    }

    [Fact]
    public void CreatesAnInstanceThatKeepsItsParentsValues()
    {
        MaterialBrowser browser = _builder.Build();

        string path = browser.Create("Brick Instance", "Masters/Surface.slmaster");

        path.Should().Be("Brick Instance.slmat");
        string written = File.ReadAllText(Path.Combine(_builder.Folder, path));
        written.Should().Be("""{ "parent": "Masters/Surface.slmaster", "parameters": {} }""");
    }
}
