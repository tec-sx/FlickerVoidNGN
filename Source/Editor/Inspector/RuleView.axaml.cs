using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Straylight.Editor.Inspector;

/// <summary>One condition or effect of a list: its kind, its place in the list and its fields.</summary>
public sealed partial class RuleView : UserControl
{
    public RuleView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
