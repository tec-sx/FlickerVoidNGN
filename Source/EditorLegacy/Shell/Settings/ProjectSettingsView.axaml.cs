using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Settings;

/// <summary>Shows a <see cref="Core.Settings.ProjectSettingsViewModel"/>: the project's settings, by page.</summary>
public sealed partial class ProjectSettingsView : UserControl
{
    public ProjectSettingsView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
