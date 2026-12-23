using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Inspector;

/// <summary>A list of rules, with the searchable menu that adds one by its kind.</summary>
public sealed partial class RuleListView : UserControl
{
    public RuleListView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private void OnAddClick(object? sender, RoutedEventArgs e)
    {
        Control? button = sender as Control;
        JsonListFieldViewModel? list = DataContext as JsonListFieldViewModel;
        if (button is not null && list is not null)
        {
            SearchMenu.Show(button, list.GetAddChoices(), MenuGrouping.Separators);
        }
    }
}
