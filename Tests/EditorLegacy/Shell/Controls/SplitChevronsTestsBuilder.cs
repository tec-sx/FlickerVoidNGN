using Avalonia.Controls;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Controls;

namespace FlickerVoid.EditorLegacy.Tests.Controls;

/// <summary>Shows a grid split in two panes, 300 and 500 px, with the chevrons on its splitter, in a headless window.</summary>
internal sealed class SplitChevronsTestsBuilder
{
    private Window? _window;

    public Grid Grid { get; private set; } = null!;

    public Border First { get; private set; } = null!;

    public Border Second { get; private set; } = null!;

    public SplitChevrons Chevrons { get; private set; } = null!;

    /// <summary>Runs <paramref name="test"/> on the headless UI thread with the split shown.</summary>
    public async Task Run(Action test)
    {
        await HeadlessEditor.Session.Dispatch(
            () =>
            {
                Show();
                test();
                _window!.Close();
            },
            CancellationToken.None);
    }

    /// <summary>Lets the layout catch up with a change, as the next frame would.</summary>
    public static void Settle() => Dispatcher.UIThread.RunJobs();

    private void Show()
    {
        First = new Border();
        Second = new Border();
        Chevrons = new SplitChevrons();
        GridSplitter splitter = new() { ResizeDirection = GridResizeDirection.Columns };
        Grid = new Grid { ColumnDefinitions = new ColumnDefinitions("300,Auto,*") };
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(Chevrons, 1);
        Grid.SetColumn(Second, 2);
        Grid.Children.Add(First);
        Grid.Children.Add(splitter);
        Grid.Children.Add(Second);
        Grid.Children.Add(Chevrons);
        _window = new Window { Width = 800, Height = 400, Content = Grid };
        _window.Show();
        Settle();
    }
}
