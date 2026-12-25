using System.Text.Json.Nodes;

namespace Straylight.Framework.Tests;

public sealed class GameProgramTests : IDisposable
{
    private readonly GameProgramTestsBuilder _builder = new GameProgramTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASetupTakesTheProjectsFilesByTheirExtensions()
    {
        GameOptions options = _builder.WithProject().Configure();

        options.Name.Should().Be("Hollow");
        options.Version.Should().Be("0.3");
        options.StartScene.Should().Be("Scenes/Start.slscene");
        options.Engine.SettingsFile.Should().Be("Config/Hollow.slsettings");
        options.TagsFile.Should().Be("Config/Hollow.sltags");
        options.InputMap.Should().BeNull("the project has none");
        options.Modules.Should().HaveCount(2).And.EndWith(_builder.Setup);
    }

    [Fact]
    public void PlaysTheProjectWithNoWindowForSoManyFrames()
    {
        int code = _builder.WithProject().Run("--headless", "--frames", "30");

        code.Should().Be(0);
        _builder.Told.Should().Equal("Wells.Load", "Hollow.Load", "Wells.Start", "Wells.Unload");
        _builder.Setup.End.Should().Be("2 after 0.50 s");
        _builder.Setup.Speed.Should().Be(2, "the settings file is read");
        _builder.Options!.SavesFolder.Should().BeNull("only a player's run writes into the player's folder");
    }

    [Fact]
    public void TheArgumentsGoOverTheProjectsFiles()
    {
        int code = _builder.WithProject().Run("--headless", "--frames", "1", "--scene", "Other", "--seed", "5", "--set", "test.Speed=3");

        code.Should().Be(0);
        _builder.Options!.StartScene.Should().Be("Scenes/Other.slscene");
        _builder.Options.Seed.Should().Be(5);
        _builder.Setup.Speed.Should().Be(3);
    }

    [Fact]
    public void TheGamesEndIsTheProgramsExitCode()
    {
        _builder.Setup.Code = 1;

        _builder.WithProject().Run("--headless", "--frames", "1").Should().Be(1);
    }

    [Fact]
    public void ACheckReadsTheContentAndCountsWhatIsWrong()
    {
        _builder.WithProject().Run("--check").Should().Be(0);
        _builder.WithFile("Scenes/Broken.slscene", """{ "entities": [ { "id": "0000000000000001", "wel": {} } ] }""").Run("--check").Should().Be(1);
    }

    [Fact]
    public void WritesWhatAnIdeChecksTheProjectsFilesBy()
    {
        int code = _builder.WithProject().Run("--schemas", _builder.Content);

        code.Should().Be(0);
        _builder.ReadFile(".schemas/data.schema.json").Should().Contain("\"const\":\"drink\"").And.Contain("\"$ref\":\"drink.schema.json\"");
        _builder.ReadFile(".schemas/drink.schema.json").Should().Contain("Hollow.Tag");
        _builder.ReadFile(".schemas/input.schema.json").Should().Contain("\"ShiftLeft\"").And.Contain("\"LeftTrigger\"").And.Contain("Hollow.Tag");
        _builder.ReadFile(".schemas/settings.schema.json").Should().Contain("test.Speed").And.Contain("r.AntiAliasing").And.Contain("window.Mode");
        JsonNode.Parse(_builder.ReadFile(".schemas/tags.schema.json")).Should().NotBeNull();
        JsonNode.Parse(_builder.ReadFile(".schemas/project.schema.json")).Should().NotBeNull();
    }

    [Theory]
    [InlineData("--headles")]
    [InlineData("--headless", "--frames", "ten")]
    [InlineData("--headless", "--set", "r.VSync")]
    public void ArgumentsItCannotReadEndItWithTwo(params string[] arguments)
    {
        _builder.WithProject().Run(arguments).Should().Be(2);
    }

    [Fact]
    public void ASceneThatIsNotThereEndsItWithOne()
    {
        _builder.WithProject().Run("--headless", "--scene", "Wod").Should().Be(1);
    }

    [Theory]
    [InlineData(0, "--headless", "--views")]
    [InlineData(1, "--headless", "--view", "Nowhere")]
    public void ItsViewsCanBeShownInsteadAndOneThatIsNotThereEndsItWithOne(int code, params string[] arguments)
    {
        _builder.WithProject().Run(arguments).Should().Be(code);
        _builder.Setup.HasBegun.Should().BeFalse();
    }

    [Fact]
    public void AGameNeedsItsProjectFile()
    {
        _builder.Run("--headless").Should().Be(2);
    }
}
