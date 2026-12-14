using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Controls;
using FlickerVoid.EditorLegacy.Core.Menus;
using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>
/// The setup editor's area (boards 10 to 13): the view chosen, the live bar, the pose preview and the replay; while it is shown it
/// ticks the live character each frame, as the level's viewport would.
/// </summary>
public partial class SetupEditorView : UserControl
{
    /// <summary>How often the live character is played on: about the display's rate.</summary>
    private static readonly TimeSpan s_frame = TimeSpan.FromMilliseconds(16);

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();

    public SetupEditorView()
    {
        InitializeComponent();
        _timer = new DispatcherTimer(s_frame, DispatcherPriority.Render, HandleFrame);
        AttachedToVisualTree += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
        TopBars.SizeChanged += HandleTopBarsSized;
    }

    /// <summary>The setup file's undo and redo steps.</summary>
    public UndoHistory? History
    {
        get => StatesCanvas.History;
        set
        {
            StatesCanvas.History = value;
            GraphCanvas.History = value;
        }
    }

    /// <summary>Where the replay's Save writes.</summary>
    public Func<string>? ReplayFolder
    {
        get => ReplayView.Folder;
        set => ReplayView.Folder = value;
    }

    /// <summary>Shows a line in the editor's status bar.</summary>
    public Action<string>? Status
    {
        get => ReplayView.Status;
        set => ReplayView.Status = value;
    }

    private SetupEditorViewModel? Editor => DataContext as SetupEditorViewModel;

    private void Start()
    {
        Editor?.Live.Refresh();
        _clock.Restart();
        _timer.Start();
    }

    private void HandleFrame(object? sender, EventArgs e)
    {
        float seconds = (float)_clock.Elapsed.TotalSeconds;
        _clock.Restart();
        Editor?.Live.Tick(Math.Min(seconds, 0.1f));
    }

    private void HandleFullScreenClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            window.WindowState = window.WindowState == WindowState.FullScreen ? WindowState.Maximized : WindowState.FullScreen;
        }
    }

    /// <summary>Opens the searched menu of a preview binding's many stand-ins, grouped by placed entity.</summary>
    private void HandleStandInClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: TimelinePreviewBinding binding } button)
        {
            SearchMenu.Show(button, binding.Menu, MenuGrouping.Sections, atPointer: false);
        }
    }

    private void HandlePreviewSizeClick(object? sender, RoutedEventArgs e)
    {
        bool large = !Preview.Classes.Contains("large");
        Preview.Classes.Set("large", large);
        PreviewSizeIcon.Data = large ? LucideIcons.Shrink : LucideIcons.Maximize;
    }

    private void HandleRemovePreviewTagClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: string tag })
        {
            Editor?.MotionMap.RemovePreviewTag(tag);
        }
    }

    private void HandleNewPreviewTagKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox box)
        {
            return;
        }

        Editor?.MotionMap.AddPreviewTag(box.Text ?? "");
        box.Text = "";
        if (box.FindLogicalAncestorOfType<Popup>() is { } popup)
        {
            popup.IsOpen = false;
        }

        e.Handled = true;
    }

    /// <summary>Keeps the motion map's table under the top bars, however many rows they take.</summary>
    private void HandleTopBarsSized(object? sender, SizeChangedEventArgs e)
    {
        double top = TopBars.Margin.Top + e.NewSize.Height + TopBars.Margin.Bottom;
        MotionMapView.Padding = new Avalonia.Thickness(0, top, 0, 0);
    }
}
