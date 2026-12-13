using FlickerVoid.EngineLegacy.Runtime.Debugging;

namespace FlickerVoid.EngineLegacy.Runtime.Settings;

/// <summary>
/// The player's settings: the console's saved variables the player set apart from what the project's settings give, kept in a
/// settings file in the user's folder and read over the project's. Load it after the project's settings, and save it once the player
/// has changed something, such as when a settings page closes.
/// </summary>
public sealed class UserSettings(IDebugConsole console, string path)
{
    private readonly Dictionary<string, string> _project = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The player's settings file, such as Settings.fvsettings in the game's folder in the user's local application data.</summary>
    public string Path => path;

    /// <summary>Remembers the values the project's settings gave, then sets those the player's file names; returns what it skipped and why.</summary>
    public IReadOnlyList<string> Load()
    {
        _project.Clear();
        List<ConsoleVariable> variables = SettingsFile.FindSaved(console);
        foreach (ConsoleVariable variable in variables)
        {
            _project[variable.Name] = variable.Text;
        }

        return SettingsFile.LoadOver(path, console);
    }

    /// <summary>
    /// Writes the saved variables whose values differ from the project's to the player's file, or removes the file when none do;
    /// returns why it could not, or null.
    /// </summary>
    public string? Save()
    {
        List<ConsoleVariable> variables = SettingsFile.FindSaved(console);
        List<ConsoleVariable> changed = [.. variables.Where(IsSetApart)];
        try
        {
            Write(changed);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"The settings could not be saved: {exception.Message}";
        }
    }

    private void Write(List<ConsoleVariable> changed)
    {
        if (changed.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        string? folder = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        string json = SettingsFile.Write(changed, schema: null);
        File.WriteAllText(path, json);
    }

    private bool IsSetApart(ConsoleVariable variable)
    {
        if (_project.TryGetValue(variable.Name, out string? project))
        {
            return variable.Text != project;
        }

        return !variable.IsDefault;
    }
}
