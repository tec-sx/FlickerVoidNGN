using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace FlickerVoid.EditorLegacy.Controls;

/// <summary>
/// Two chevrons on the splitter of a grid split in two columns: one gives the left pane the whole width, the other the right
/// pane, and either, clicked again, puts the split back as it was. Placed in the splitter's column of that grid.
/// </summary>
public sealed class SplitChevrons : StackPanel
{
    private GridLength _firstWidth;
    private GridLength _secondWidth;

    public SplitChevrons()
    {
        Spacing = 2;
        Width = 16;
        Margin = new Thickness(-8, 0);
        ZIndex = 11;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Children.Add(CreateButton(LucideIcons.Back, "Right pane full", HandleTowardFirstClick));
        Children.Add(CreateButton(LucideIcons.Next, "Left pane full", HandleTowardSecondClick));
    }

    /// <summary>Which pane has the whole width: 0 for the left, 2 for the right; null while split.</summary>
    public int? Full { get; private set; }

    /// <summary>Raised after a pane takes the whole width or the split comes back.</summary>
    public event Action<SplitChevrons>? Toggled;

    /// <summary>Gives the column the whole width, or puts the split back when one already has it.</summary>
    public void Toggle(int column)
    {
        if (Parent is not Grid grid || grid.ColumnDefinitions.Count != 3)
        {
            return;
        }

        if (Full is not null)
        {
            grid.ColumnDefinitions[0].Width = _firstWidth;
            grid.ColumnDefinitions[2].Width = _secondWidth;
            Full = null;
        }
        else
        {
            _firstWidth = grid.ColumnDefinitions[0].Width;
            _secondWidth = grid.ColumnDefinitions[2].Width;
            int hidden = 2 - column;
            grid.ColumnDefinitions[column].Width = new GridLength(1, GridUnitType.Star);
            grid.ColumnDefinitions[hidden].Width = new GridLength(0);
            Full = column;
        }

        // Kept whole on the window's side of the splitter while it lies along an edge.
        Margin = Full switch
        {
            0 => new Thickness(-16, 0, 0, 0),
            2 => new Thickness(0, 0, -16, 0),
            _ => new Thickness(-8, 0),
        };

        foreach (Control child in grid.Children)
        {
            int at = Grid.GetColumn(child);
            if (at != 1)
            {
                child.IsVisible = Full is null || at == Full;
            }
            else if (child is GridSplitter splitter)
            {
                splitter.IsVisible = Full is null;
            }
        }

        Toggled?.Invoke(this);
    }

    private static Button CreateButton(Avalonia.Media.Geometry icon, string tip, EventHandler<RoutedEventArgs> click)
    {
        Button button = new() { Content = new PathIcon { Data = icon } };
        button.Classes.Add("icon");
        button.Classes.Add("small");
        button.Classes.Add("splitChevron");
        ToolTip.SetTip(button, tip);
        button.Click += click;
        return button;
    }

    private void HandleTowardFirstClick(object? sender, RoutedEventArgs e) => Toggle(2);

    private void HandleTowardSecondClick(object? sender, RoutedEventArgs e) => Toggle(0);
}
