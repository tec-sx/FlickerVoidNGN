using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// Shows a <see cref="NewCharacterViewModel"/>: plays its preview about thirty times a second at the preview's shape, and takes Escape and Enter for
/// Cancel and Create.
/// </summary>
public sealed partial class NewCharacterView : UserControl
{
    private const double MostSecondsATick = 0.1;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(33);

    private readonly TextBox _name;
    private readonly CharacterSketch _sketch;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private NewCharacterViewModel? _viewModel;

    public NewCharacterView()
    {
        AvaloniaXamlLoader.Load(this);
        _name = this.GetControl<TextBox>("NameBox");
        _sketch = this.GetControl<CharacterSketch>("Sketch");
        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += HandleTick;
        AddHandler(KeyDownEvent, HandleEnterBeforeButtons, RoutingStrategies.Tunnel);
        KeyDown += HandleKeyDown;
    }

    /// <summary>Takes Escape as Cancel and Enter as Create.</summary>
    public static bool HandleKey(NewCharacterViewModel popover, Key key)
    {
        switch (key)
        {
            case Key.Escape:
                popover.CancelCommand.Execute(null);
                return true;
            case Key.Enter:
                popover.CreateCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        _viewModel = DataContext as NewCharacterViewModel;
        if (_viewModel is null)
        {
            _timer.Stop();
            return;
        }

        _clock.Restart();
        _timer.Start();
        Dispatcher.UIThread.Post(FocusName, DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    private void FocusName()
    {
        _name.Focus();
        _name.SelectAll();
    }

    private void HandleTick(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        double seconds = Math.Min(_clock.Elapsed.TotalSeconds, MostSecondsATick);
        _clock.Restart();
        Avalonia.Size area = _sketch.Bounds.Size;
        if (area.Height > 0)
        {
            _viewModel.Aspect = (float)(area.Width / area.Height);
        }

        _viewModel.Tick((float)seconds);
    }

    /// <summary>Takes Enter as Create before a focused button or the name's field takes it; an open list takes it first.</summary>
    private void HandleEnterBeforeButtons(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null || e.Key != Key.Enter || e.Source is not (Button or TextBox))
        {
            return;
        }

        e.Handled = HandleKey(_viewModel, e.Key);
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null || e.Handled)
        {
            return;
        }

        e.Handled = HandleKey(_viewModel, e.Key);
    }

    private void HandleMaleClick(object? sender, RoutedEventArgs e) => SetFemale(false);

    private void HandleFemaleClick(object? sender, RoutedEventArgs e) => SetFemale(true);

    private void HandleTwoLegsClick(object? sender, RoutedEventArgs e) => SetFourLegs(false);

    private void HandleFourLegsClick(object? sender, RoutedEventArgs e) => SetFourLegs(true);

    private void SetFemale(bool female)
    {
        if (_viewModel is not null)
        {
            _viewModel.IsFemale = female;
        }
    }

    private void SetFourLegs(bool four)
    {
        if (_viewModel is not null)
        {
            _viewModel.HasFourLegs = four;
        }
    }
}
