using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Runtime.Settings;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Settings;

public sealed class UserSettingsTests : IDisposable
{
    private readonly UserSettingsTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ReadsThePlayersFileOverTheProjectsSettings()
    {
        UserSettings settings = _builder.WithProject("""{ "audio.Master": 0.5 }""").WithPlayersFile("""{ "r.Switch": true }""").Build();

        IReadOnlyList<string> problems = settings.Load();

        problems.Should().BeEmpty();
        _builder.Volume.Value.Should().Be(0.5f, "what the player never set stays as the project says");
        _builder.Switch.Value.Should().BeTrue();
    }

    [Fact]
    public void WritesOnlyWhatThePlayerSetApartFromTheProject()
    {
        UserSettings settings = _builder.WithProject("""{ "audio.Master": 0.5 }""").Build();
        settings.Load();

        _builder.Switch.Value = true;
        _builder.Volume.Value = 0.5f;
        settings.Save();

        JsonNode written = JsonNode.Parse(File.ReadAllText(_builder.FilePath))!;
        written.AsObject().Select(property => property.Key).Should().Equal("r.Switch");
        written["r.Switch"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void ASettingPutBackAsTheProjectSaysLeavesTheFile()
    {
        UserSettings settings = _builder.WithProject("""{ "audio.Master": 0.5 }""").WithPlayersFile("""{ "audio.Master": 0.8 }""").Build();
        settings.Load();

        _builder.Volume.Value = 0.5f;
        settings.Save();

        File.Exists(_builder.FilePath).Should().BeFalse("nothing is set apart from the project any more");
    }

    [Fact]
    public void SkipsWhatItCantReadAndSaysWhy()
    {
        UserSettings settings = _builder.WithPlayersFile("""{ "r.Switch": "maybe", "r.Gone": 1 }""").Build();

        IReadOnlyList<string> problems = settings.Load();

        problems.Should().HaveCount(2);
        _builder.Switch.Value.Should().BeFalse();
    }

    [Fact]
    public void LoadsNothingAndSavesIntoAFolderNotThereYet()
    {
        UserSettings settings = _builder.Build();

        IReadOnlyList<string> problems = settings.Load();
        _builder.Volume.Value = 0.25f;
        settings.Save();

        problems.Should().BeEmpty();
        File.Exists(_builder.FilePath).Should().BeTrue();
    }
}
