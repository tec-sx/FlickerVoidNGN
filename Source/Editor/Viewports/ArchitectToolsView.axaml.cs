using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Viewports;

/// <summary>The Tool tab inside a building or while one is drawn.</summary>
public sealed partial class ArchitectToolsView : UserControl
{
    public ArchitectToolsView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
