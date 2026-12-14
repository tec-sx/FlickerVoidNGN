using System.ComponentModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Core.Environments;
using FlickerVoid.EditorLegacy.Core.Undo;

namespace FlickerVoid.EditorLegacy.Environments;

/// <summary>
/// The Day dock under the viewport: the values at the cursor's hour on the left, the hour ruler, the selected colors' strips and
/// the selected numbers' curves on the right, and the hour, play and speed over them. While playing, the hour moves on with
/// every frame the window draws, not on a timer, which the viewport's drawing would hold back.
/// </summary>
public partial class EnvironmentEditorView : UserControl
{
    private EnvironmentEditorViewModel? _watched;
    private bool _attached;
    private bool _frameRequested;
    private TimeSpan? _lastFrame;

    public EnvironmentEditorView()
    {
        InitializeComponent();
        UndoShortcuts.Attach(this, () => History);
        DataContextChanged += HandleDataContextChanged;
    }

    /// <summary>The environment file's undo and redo steps.</summary>
    public UndoHistory? History { get; set; }

    /// <summary>Raised by Close.</summary>
    public event Action? CloseRequested;

    private EnvironmentEditorViewModel? Editor => DataContext as EnvironmentEditorViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        RequestFrame();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Starts each environment with the whole day in view.</summary>
    private void FitLater() => Dispatcher.UIThread.Post(() => Editor?.Curves.Fit(), DispatcherPriority.Loaded);

    private void HandleDataContextChanged(object? sender, EventArgs e)
    {
        _watched?.PropertyChanged -= HandleEditorChanged;
        _watched = Editor;
        _watched?.PropertyChanged += HandleEditorChanged;
        FitLater();
        RequestFrame();
    }

    private void HandleEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EnvironmentEditorViewModel.IsPlaying))
        {
            RequestFrame();
        }
    }

    /// <summary>Asks for the next frame while the day plays here; it stops asking once the day stops.</summary>
    private void RequestFrame()
    {
        if (!_attached || Editor is not { IsPlaying: true })
        {
            _lastFrame = null;
            return;
        }

        if (_frameRequested)
        {
            return;
        }

        TopLevel? top = TopLevel.GetTopLevel(this);
        if (top is null)
        {
            return;
        }

        _frameRequested = true;
        top.RequestAnimationFrame(HandleFrame);
    }

    private void HandleFrame(TimeSpan time)
    {
        _frameRequested = false;
        if (_lastFrame is { } last && IsEffectivelyVisible)
        {
            TimeSpan passed = time - last;
            Editor?.Advance(passed.TotalSeconds);
        }

        _lastFrame = time;
        RequestFrame();
    }

    private void HandleClose(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke();

    private void HandleRemoveCurve(object? sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { DataContext: EnvironmentValueViewModel value })
        {
            Editor?.RemoveCurve(value);
        }
    }
}
