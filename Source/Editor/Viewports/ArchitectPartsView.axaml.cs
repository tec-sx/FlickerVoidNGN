using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Viewports;

/// <summary>The outliner's Parts tab inside a building; Delete takes the picked part out, as the viewport's Delete does.</summary>
public sealed partial class ArchitectPartsView : UserControl
{
    public ArchitectPartsView()
    {
        AvaloniaXamlLoader.Load(this);
        ListBox list = this.GetControl<ListBox>("PartList");
        list.AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        ArchitectToolsViewModel? tools = DataContext as ArchitectToolsViewModel;
        if (e.Key != Key.Delete || tools is null)
        {
            return;
        }

        tools.RemovePart();
        e.Handled = true;
    }
}
