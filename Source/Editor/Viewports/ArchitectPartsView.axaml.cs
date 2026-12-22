using System.ComponentModel;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Viewports;

/// <summary>The outliner's Parts tab inside a building; Delete takes the picked part out, as the viewport's Delete does.</summary>
public sealed partial class ArchitectPartsView : UserControl
{
    private readonly ListBox _list;

    public ArchitectPartsView()
    {
        AvaloniaXamlLoader.Load(this);
        _list = this.GetControl<ListBox>("PartList");
        _list.AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
    }

    private void HandleSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _list.ItemCount == 0)
        {
            return;
        }

        if (_list.SelectedItem is null)
        {
            _list.SelectedItem = _list.Items[0];
        }

        _list.ScrollIntoView(_list.SelectedIndex);
        _list.UpdateLayout();
        Control? row = _list.ContainerFromIndex(_list.SelectedIndex);
        row?.Focus();
        e.Handled = true;
    }

    private void HandleMenuOpening(object? sender, CancelEventArgs e)
    {
        ContextMenu menu = (ContextMenu)sender!;
        MenuItem delete = (MenuItem)menu.Items[0]!;
        delete.CommandParameter = _list.SelectedItem;
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        ArchitectToolsViewModel? tools = DataContext as ArchitectToolsViewModel;
        if (e.Key != Key.Delete || tools is null)
        {
            return;
        }

        tools.RemoveListedPart(_list.SelectedItem as ArchitectPart);
        e.Handled = true;
    }
}
