using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Settings;

/// <summary>The settings page: a key pressed while a binding listens becomes its key, before anything else sees it.</summary>
public sealed partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not SettingsViewModel settings)
        {
            return;
        }

        ViewportKey? key = ViewportKeys.From(e.Key);
        if (key is null)
        {
            return;
        }

        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (settings.TakeKey(key.Value, ctrl))
        {
            e.Handled = true;
        }
    }
}
