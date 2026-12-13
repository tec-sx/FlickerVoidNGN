using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Ui.Xaml;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Ui.Tests.Xaml;

/// <summary>
/// Builds a view without a GPU over a list of three named items, each a button, in a panel that hands the item in focus to its view
/// model, beside a button outside it.
/// </summary>
internal sealed class FocusedItemTestsBuilder : IDisposable
{
    private const string Xaml = """
        <StackPanel xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:ui="clr-namespace:FlickerVoid.EngineLegacy.Ui.Xaml;assembly=FlickerVoid.EngineLegacy.Ui"
                    HorizontalAlignment="Left" VerticalAlignment="Top">
          <Button x:Name="Outside" Width="200" Height="40" Content="Outside" />
          <ItemsControl x:Name="Items" ItemsSource="{Binding Items}" Focusable="False"
                        ui:FocusedItem.IsEnabled="True" ui:FocusedItem.Item="{Binding Focused, Mode=OneWayToSource}">
            <ItemsControl.ItemTemplate>
              <DataTemplate>
                <Button Width="200" Height="40" Content="{Binding Name}" />
              </DataTemplate>
            </ItemsControl.ItemTemplate>
          </ItemsControl>
        </StackPanel>
        """;

    private readonly InputState _input = new();
    private XamlView? _view;

    public FocusedItemTestsBuilder()
    {
        NoesisRuntime.Start(NullLogger.Instance);
    }

    public Page Model { get; } = new();

    public XamlView View => _view ??= Build();

    /// <summary>Focuses the button of the item, or the button outside the list when there is none.</summary>
    public void Focus(Item? item)
    {
        Noesis.Button button = Find(item);
        button.Focus();
        View.Update(_input, 1f / 60);
    }

    public void Dispose() => _view?.Dispose();

    private Noesis.Button Find(Item? item)
    {
        if (item is null)
        {
            return (Noesis.Button)View.Content.FindName("Outside");
        }

        Noesis.ItemsControl items = (Noesis.ItemsControl)View.Content.FindName("Items");
        Noesis.DependencyObject container = items.ItemContainerGenerator.ContainerFromItem(item);
        return (Noesis.Button)Noesis.VisualTreeHelper.GetChild(container, 0);
    }

    private XamlView Build()
    {
        Noesis.FrameworkElement content = (Noesis.FrameworkElement)Noesis.GUI.ParseXaml(Xaml);
        content.DataContext = Model;
        XamlView view = new(content, 1280, 720);
        view.Update(_input, 0);
        return view;
    }

    public sealed class Page
    {
        public List<Item> Items { get; } = [new Item("One"), new Item("Two"), new Item("Three")];

        public object? Focused { get; set; }
    }

    public sealed record Item(string Name);
}
