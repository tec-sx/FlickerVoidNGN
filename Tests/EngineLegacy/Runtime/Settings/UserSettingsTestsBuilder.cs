using FlickerVoid.EngineLegacy.Runtime.Debugging;
using FlickerVoid.EngineLegacy.Runtime.Settings;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Settings;

/// <summary>
/// Builds the player's settings over a console with a volume (default 1) and a switch (default off), the project's settings already
/// applied, with the player's file in a temporary folder that is not there until something is written.
/// </summary>
internal sealed class UserSettingsTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string _project = "{}";
    private string? _player;

    public UserSettingsTestsBuilder()
    {
        FilePath = Path.Combine(_folder, "Settings.fvsettings");
    }

    public ConsoleVariable<float> Volume { get; } = ConsoleVariable.Create("audio.Master", "A volume.", 1f);

    public ConsoleVariable<bool> Switch { get; } = ConsoleVariable.Create("r.Switch", "A switch.", false);

    public string FilePath { get; }

    public UserSettingsTestsBuilder WithProject(string json)
    {
        _project = json;
        return this;
    }

    public UserSettingsTestsBuilder WithPlayersFile(string json)
    {
        _player = json;
        return this;
    }

    public UserSettings Build()
    {
        DebugConsole console = new();
        console.Add(Volume);
        console.Add(Switch);
        SettingsFile.Apply(_project, console);
        if (_player is not null)
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(FilePath, _player);
        }

        return new UserSettings(console, FilePath);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
