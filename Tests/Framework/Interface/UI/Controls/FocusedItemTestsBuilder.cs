using System;
using System.Collections.Generic;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>A list of three named items, each a button, in a part that hands the item in focus to its view model, beside a button outside it.</summary>
public sealed class FocusedItemTestsBuilder : IDisposable
{
    private const string Xaml = "<StackPanel " + ControlView.Namespaces + " HorizontalAlignment=\"Left\" VerticalAlignment=\"Top\">"
        + "<Button x:Name=\"Outside\" Width=\"200\" Height=\"40\" Content=\"Outside\" />"
        + "<ItemsControl x:Name=\"Items\" ItemsSource=\"{Binding Items}\" Focusable=\"False\""
        + " ui:FocusedItem.IsEnabled=\"True\" ui:FocusedItem.Item=\"{Binding Focused, Mode=OneWayToSource}\">"
        + "<ItemsControl.ItemTemplate><DataTemplate><Button Width=\"200\" Height=\"40\" Content=\"{Binding Name}\" /></DataTemplate></ItemsControl.ItemTemplate>"
        + "</ItemsControl></StackPanel>";

    private readonly ControlView _view = new ControlView();

    public FocusedItemTestsBuilder()
    {
        _view.Show(Xaml, Model);
        _view.Frame();
    }

    public Page Model { get; } = new Page();

    /// <summary>Focuses the button of the item, or the button outside the list for none.</summary>
    public void Focus(Item? item)
    {
        Noesis.Button button = Find(item);
        button.Focus();
        _view.Frame();
    }

    public void Dispose()
    {
        _view.Dispose();
    }

    private Noesis.Button Find(Item? item)
    {
        if (item is null)
        {
            return _view.Find<Noesis.Button>("Outside");
        }

        Noesis.ItemsControl items = _view.Find<Noesis.ItemsControl>("Items");
        Noesis.DependencyObject container = items.ItemContainerGenerator.ContainerFromItem(item);
        return (Noesis.Button)Noesis.VisualTreeHelper.GetChild(container, 0);
    }

    public sealed class Page
    {
        public List<Item> Items { get; } = new List<Item> { new Item("One"), new Item("Two"), new Item("Three") };

        public object? Focused { get; set; }
    }

    public sealed class Item
    {
        public Item(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
