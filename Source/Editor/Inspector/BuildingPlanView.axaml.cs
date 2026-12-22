using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Inspector;

/// <summary>The selected storey and its plan collections, all at the same indentation.</summary>
public sealed partial class BuildingPlanView : UserControl
{
    public BuildingPlanView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
