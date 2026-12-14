using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Controls;

namespace FlickerVoid.EditorLegacy.Tests.Controls;

/// <summary>
/// Shows a view's top bars in a headless window of a given width: the views on the left (300 px), a filter in the middle (140 to
/// 300 px) and the preview on the right (260 px), each 30 px high.
/// </summary>
internal sealed class OverlayBarsTestsBuilder
{
    private Window? _window;

    public double Width { get; set; } = 1200;

    public OverlayBars Bars { get; private set; } = null!;

    public Border Views { get; private set; } = null!;

    public Border Filter { get; private set; } = null!;

    public Border Preview { get; private set; } = null!;

    /// <summary>Shows a single bar of four buttons, each an icon and a word, as a view's bar of views is, in place of the three.</summary>
    public bool WithWordedBar { get; set; }

    /// <summary>The worded bar's buttons' words.</summary>
    public List<TextBlock> Words { get; } = [];

    public Window Window => _window!;

    /// <summary>Runs <paramref name="test"/> on the headless UI thread with the bars shown.</summary>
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
        if (WithWordedBar)
        {
            ShowWordedBar();
            return;
        }

        Views = new Border { Width = 300, Height = 30 };
        Filter = new Border { MinWidth = 140, MaxWidth = 300, Height = 30 };
        Preview = new Border { Width = 260, Height = 30 };
        OverlayBars.SetSide(Filter, HorizontalAlignment.Center);
        OverlayBars.SetSide(Preview, HorizontalAlignment.Right);
        Bars = new OverlayBars { Spacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { Views, Filter, Preview } };
        _window = new Window { Width = Width, Height = 400, Content = Bars };
        _window.Show();
        Settle();
    }

    private void ShowWordedBar()
    {
        StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (string name in (string[])["States", "Pose graph", "Timelines", "Motion map"])
        {
            TextBlock word = new() { Text = name, VerticalAlignment = VerticalAlignment.Center };
            PathIcon icon = new() { Data = LucideIcons.Play };
            StackPanel content = new() { Orientation = Orientation.Horizontal, Spacing = 6, Children = { icon, word } };
            ToggleButton button = new() { Content = content };
            button.Classes.Add("viewportIcon");
            button.Classes.Add("text");
            Words.Add(word);
            buttons.Children.Add(button);
        }

        Views = new Border { Child = buttons };
        Views.Classes.Add("viewportBar");
        Bars = new OverlayBars { Spacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { Views } };
        _window = new Window { Width = Width, Height = 400, Content = Bars };
        _window.Show();
        Settle();
    }
}
