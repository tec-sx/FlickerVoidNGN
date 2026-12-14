using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Viewports;

public sealed partial class ToolRailView : UserControl
{
    public ToolRailView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
