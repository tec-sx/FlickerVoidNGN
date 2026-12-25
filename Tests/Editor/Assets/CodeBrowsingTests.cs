namespace Straylight.Editor.Assets.Tests;

public sealed class CodeBrowsingTests : IDisposable
{
    private const string JsonContext = """
        namespace Cellar.Gameplay;

        public sealed partial class CellarJsonContext : JsonSerializerContext;
        """;

    private readonly AssetBrowserViewModelTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ShowsTheCodeFolderAsASecondRootWithoutBuildOutput()
    {
        AssetBrowserViewModel browser = _builder
            .WithContentFile("Scenes/Room.slscene")
            .WithCodeFile("Gameplay/Cellar.Gameplay.csproj")
            .WithCodeFile("Gameplay/Barrel.cs")
            .WithCodeFile("Gameplay/obj/Barrel.g.cs")
            .BuildWithCode();

        browser.Folders.Should().HaveCount(2);
        AssetFolder code = browser.Folders[1];
        code.Name.Should().Be("Code");
        code.Children.Should().ContainSingle().Which.Name.Should().Be("Gameplay");
        browser.SelectedFolder = code.Children[0];
        browser.Assets.Should().ContainSingle(static asset => asset.Type == AssetTypes.Code).Which.Name.Should().Be("Barrel");
        browser.GetFullPath(browser.Assets[0]).Should().EndWith(Path.Combine("_Code", "Gameplay", "Barrel.cs"));
    }

    [Fact]
    public void ListsACopiedKitsContentUnderTheKitsNameAndNotAsCode()
    {
        AssetBrowserViewModel browser = _builder.WithCopiedKit().BuildWithCode();

        IReadOnlyList<AssetEntry> found = browser.FindFiles("Aim");

        found.Should().ContainSingle().Which.Path.Should().Be("Kits/Handling/Aim.slmat");
        browser.Folders.Select(static folder => folder.Name).Should().Equal("Content", "Handling", "Code");
        browser.Folders[2].Children[0].Children.Should().BeEmpty("its content is listed above");
    }

    [Fact]
    public void LeavesCodeFilesToTheIde()
    {
        AssetBrowserViewModel browser = _builder.WithCodeFile("Gameplay/Barrel.cs").BuildWithCode();
        browser.SelectedFolder = browser.Folders[1].Children[0];
        browser.SelectedAsset = browser.Assets[0];

        browser.Delete();
        browser.Create(AssetTypes.Scene);

        _builder.CodeFileExists("Gameplay/Barrel.cs").Should().BeTrue();
        _builder.CodeFileExists("Gameplay/New Scene.slscene").Should().BeFalse();
        browser.Status.Should().Contain("code");
    }
}
