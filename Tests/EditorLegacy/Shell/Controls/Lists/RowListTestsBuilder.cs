using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Controls.Lists;

namespace FlickerVoid.EditorLegacy.Tests.Controls.Lists;

/// <summary>Shows a row list of two rows, Hip and Spine, with an Add joint button, in a headless window over the editor's theme.</summary>
internal sealed class RowListTestsBuilder
{
    private Window? _window;

    public RowList List { get; private set; } = null!;

    public int AddClicks { get; private set; }

    public bool IsSelectable { get; set; } = true;

    public string? AddText { get; set; } = "Add joint";

    /// <summary>The panel's brush, the theme's well brush and the list's own.</summary>
    public IBrush? PanelBrush => Application.Current!.FindResource("EditorPanelBrush") as IBrush;

    public IBrush? WellBrush => Application.Current!.FindResource("EditorListBrush") as IBrush;

    /// <summary>Runs <paramref name="test"/> on the headless UI thread with the list shown.</summary>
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
        List = new RowList { ItemsSource = new[] { "Hip", "Spine" }, AddText = AddText, IsSelectable = IsSelectable };
        List.AddClick += (_, _) => AddClicks++;
        _window = new Window { Width = 300, Height = 400, Content = new StackPanel { Children = { List } } };
        _window.Show();
        Settle();
    }
}
