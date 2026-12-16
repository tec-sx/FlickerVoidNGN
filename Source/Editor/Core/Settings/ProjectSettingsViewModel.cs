using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Scenes;

using Straylight.Engine.Services.Configuration;

namespace Straylight.Editor.Core.Settings;

/// <summary>
/// The project settings window: its Graphics page lists the game's saved rendering console variables (<c>r.</c>), and setting one
/// sets it in the edited game and writes the project's settings file (<see cref="SettingsFile.FileName"/>), which the game reads
/// when it starts and which can be edited by hand when a setting breaks the editor.
/// </summary>
public sealed partial class ProjectSettingsViewModel : ObservableObject, IDisposable
{
    public const string GraphicsPrefix = "r.";

    private readonly EditorScene _scene;

    public ProjectSettingsViewModel(EditorScene scene)
    {
        _scene = scene;
        _scene.Opened += Rebuild;
        _scene.SettingsChanged += Refresh;
        Graphics = CreateSettings(GraphicsPrefix);
    }

    [ObservableProperty]
    public partial IReadOnlyList<SettingViewModel> Graphics { get; private set; }

    /// <summary>Where the settings are kept, for the person to edit by hand.</summary>
    public string FileNote
    {
        get
        {
            string? file = _scene.View.SettingsFile;
            if (file is null)
            {
                return "The game names no settings file, so changes here last until the editor closes.";
            }

            return "Kept in the project's content as " + file + "; remove a line there to put a setting back to its default.";
        }
    }

    /// <summary>Puts every saved setting back to its default and writes the file.</summary>
    [RelayCommand]
    public void ResetToDefaults()
    {
        ReadOnlySpan<ConfigVariable> variables = _scene.Game.Engine.Configuration.Variables;
        foreach (ConfigVariable variable in variables)
        {
            if (variable.Saved)
            {
                variable.Reset();
            }
        }

        Save();
        Refresh();
    }

    public void Dispose()
    {
        _scene.Opened -= Rebuild;
        _scene.SettingsChanged -= Refresh;
    }

    private List<SettingViewModel> CreateSettings(string prefix)
    {
        ReadOnlySpan<ConfigVariable> variables = _scene.Game.Engine.Configuration.Variables;
        List<SettingViewModel> settings = [];
        foreach (ConfigVariable variable in variables)
        {
            if (variable.Saved && variable.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                SettingViewModel setting = CreateSetting(variable);
                settings.Add(setting);
            }
        }

        return settings;
    }

    private SettingViewModel CreateSetting(ConfigVariable variable)
    {
        if (variable.Kind == ConfigValueKind.Boolean)
        {
            return new SwitchSettingViewModel(variable, Save);
        }

        if (variable.Choices.Length > 0)
        {
            return new ChoiceSettingViewModel(variable, Save);
        }

        return new TextSettingViewModel(variable, Save);
    }

    private void Save()
    {
        string? file = _scene.View.SettingsFile;
        if (file is null)
        {
            return;
        }

        string json = _scene.Game.Engine.Configuration.Write(null);
        string fullPath = Path.Combine(_scene.ContentFolder, file);
        File.WriteAllText(fullPath, json, Encoding.UTF8);
    }

    private void Rebuild()
    {
        Graphics = CreateSettings(GraphicsPrefix);
    }

    private void Refresh()
    {
        foreach (SettingViewModel setting in Graphics)
        {
            setting.Refresh();
        }
    }
}
