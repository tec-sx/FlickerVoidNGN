using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Viewports;

/// <summary>The outliner's Parts tab inside a building.</summary>
public sealed partial class ArchitectPartsView : UserControl
{
    public ArchitectPartsView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
