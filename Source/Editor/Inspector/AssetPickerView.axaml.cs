using Avalonia.Controls;
using Avalonia.Interactivity;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Inspector;

/// <summary>An asset field's picker; its open button raises <see cref="OpenRequestedEvent"/>, which the window holding it answers.</summary>
public sealed partial class AssetPickerView : UserControl
{
    public static readonly RoutedEvent<OpenAssetEventArgs> OpenRequestedEvent =
        RoutedEvent.Register<AssetPickerView, OpenAssetEventArgs>("OpenRequested", RoutingStrategies.Bubble);

    public AssetPickerView()
    {
        InitializeComponent();
    }

    private void HandleOpenClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not AssetPickerViewModel { Current: { Length: > 0 } path })
        {
            return;
        }

        OpenAssetEventArgs open = new(OpenRequestedEvent, path);
        RaiseEvent(open);
    }
}
