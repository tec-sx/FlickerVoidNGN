using System.Xml.Linq;

namespace Straylight.Tools.Project.Tests;

public sealed class NewGameTests : IDisposable
{
    private readonly string _parent = Directory.CreateTempSubdirectory("straylight-new-").FullName;

    public void Dispose()
    {
        Directory.Delete(_parent, true);
    }

    [Fact]
    public void Write_MakesTheTemplateUnderTheGamesName()
    {
        NewGame game = Create();

        string folder = game.Write(_parent, "Harbour");

        folder.Should().Be(Path.Combine(_parent, "Harbour"));
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            file.Should().NotContain("Template");
            File.ReadAllText(file).Should().NotContain("Template", file);
        }

        File.Exists(Path.Combine(folder, "Source", "Game", "Config", "Harbour.slproject")).Should().BeTrue();
        GameFolder.Find(folder)!.Name.Should().Be("Harbour");
        ReadList(folder, "Extension").Should().Be("Camera");
        ReadList(folder, "Module").Should().BeNull();
    }

    [Fact]
    public void Write_ListsWhatWasAskedForAndWhatThatNeeds()
    {
        NewGame game = Create();
        game.AddExtension("Terrain");
        game.AddKit("Abilities");
        game.AddKit("Handling");
        game.AddKit("Attributes");

        string folder = game.Write(_parent, "Harbour");

        ReadList(folder, "Extension").Should().Be("Camera;Terrain;Props");
        ReadList(folder, "Module").Should().Be("Attributes;Abilities;Handling");
    }

    [Fact]
    public void Add_WhenTheEngineHasNoSuchName_NamesThoseItHas()
    {
        NewGame game = Create();

        Action extension = () => game.AddExtension("Terain");
        Action kit = () => game.AddKit("Invntory");

        extension.Should().Throw<InvalidOperationException>().WithMessage("*extension called Terain*Terrain*");
        kit.Should().Throw<InvalidOperationException>().WithMessage("*kit called Invntory*Inventory*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("Two Words")]
    [InlineData("9Lives")]
    [InlineData("A.Game")]
    public void Write_RefusesANameThatCantBeANamespace(string name)
    {
        Action write = () => Create().Write(_parent, name);

        write.Should().Throw<InvalidOperationException>();
        Directory.EnumerateFileSystemEntries(_parent).Should().BeEmpty();
    }

    [Fact]
    public void Write_LeavesAFolderThatIsThere()
    {
        Directory.CreateDirectory(Path.Combine(_parent, "Harbour"));

        Action write = () => Create().Write(_parent, "Harbour");

        write.Should().Throw<IOException>();
        Directory.EnumerateFileSystemEntries(Path.Combine(_parent, "Harbour")).Should().BeEmpty();
    }

    /// <summary>With the kits and extensions of the engine these tests are of.</summary>
    private static NewGame Create()
    {
        string? engine = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(engine!, "FlickerVoidNGN.slnx")))
        {
            engine = Path.GetDirectoryName(engine);
        }

        return new NewGame(new ProjectCatalog(engine!, ProjectCatalog.Kits), new ProjectCatalog(engine!, ProjectCatalog.Extensions));
    }

    private static string? ReadList(string folder, string kind)
    {
        XDocument document = XDocument.Load(Path.Combine(folder, "Source", "Game", "Config", "Build.props"));
        return (string?)document.Descendants(kind).SingleOrDefault()?.Attribute("Include");
    }
}
