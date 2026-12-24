namespace Straylight.Tools.Project.Tests;

public sealed class KitCopierTests : IDisposable
{
    private readonly KitTestsBuilder _builder = new KitTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void Copy_WhenTheGameHasNoSuchModule_WritesTheKitUnderTheGamesName()
    {
        List<string> copied = _builder.Copy("Quests");

        copied.Should().Equal("Quests");
        string kit = _builder.Read("Harbour/Source/Quests/QuestsKit.cs");
        kit.Should().Contain("namespace Harbour.Quests;").And.Contain("using Straylight.Framework;");
        _builder.Read("Harbour/Source/Quests/Content/Mark.slmat").Should().Contain("Straylight.Kits.Quests", "only code is renamed");
        Directory.GetDirectories(_builder.GetPath("Harbour/Source")).Should().HaveCount(2, "nothing unfinished is left");
    }

    [Fact]
    public void Copy_TheProjectFindsTheEngineByItsPropertyAndNamesTheCommit()
    {
        string commit = _builder.Commit();

        _builder.Copy("Quests");

        string project = _builder.Read("Harbour/Source/Quests/Harbour.Quests.csproj");
        project.Should().Contain("Include=\"$(FlickerVoidEngine)Source/Framework/Root/Straylight.Framework.csproj\"");
        project.Should().Contain("Project=\"$(FlickerVoidEngine)Source/Straylight.Views.targets\"");
        project.Should().Contain("<KitCommit>" + commit + "</KitCommit>");
    }

    [Fact]
    public void Copy_WhenTheKitNeedsAnother_CopiesBoth()
    {
        List<string> copied = _builder.Copy("Perks");

        copied.Should().Equal("Perks", "Quests");
        _builder.Read("Harbour/Source/Perks/Harbour.Perks.csproj").Should().Contain("Include=\"../Quests/Harbour.Quests.csproj\"");
        _builder.Read("Harbour/Source/Perks/PerksKit.cs").Should().Contain("using Harbour.Quests;");
        File.Exists(_builder.GetPath("Harbour/Source/Quests/Harbour.Quests.csproj")).Should().BeTrue();
    }

    [Fact]
    public void Copy_WhenTheModuleIsThere_LeavesItAsItIs()
    {
        _builder.Write("Harbour/Source/Quests/Mine.cs", "// Mine");

        List<string> copied = _builder.Copy("Perks");

        copied.Should().Equal("Perks");
        Directory.GetFiles(_builder.GetPath("Harbour/Source/Quests")).Should().ContainSingle();
    }

    [Fact]
    public void Copy_WhenTheEngineHasNoSuchKit_NamesThoseItHas()
    {
        Action copy = () => _builder.Copy("Weather");

        copy.Should().Throw<DirectoryNotFoundException>().WithMessage("*Source/Weather*Perks, Quests.*");
    }

    [Fact]
    public void Find_GivesTheGameAFolderLiesIn()
    {
        _builder.Copy("Quests");

        GameFolder? game = GameFolder.Find(_builder.GetPath("Harbour/Source/Quests/Content"));

        game!.Name.Should().Be("Harbour");
        game.Root.Should().Be(_builder.GetPath("Harbour"));
        GameFolder.Find(_builder.GetPath("Engine")).Should().BeNull();
    }
}
