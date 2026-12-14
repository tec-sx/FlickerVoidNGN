using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>
/// Shows a <see cref="ModelImportViewModel"/>: plays its preview about thirty times a second at the preview's size in device
/// pixels and copies each image into a bitmap, turns the preview by drags, and takes Escape and Enter for Cancel and Import.
/// </summary>
public sealed partial class ModelImportView : UserControl
{
    private const double RadiansPerPixel = 0.01;
    private const double MostSecondsATick = 0.1;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(33);

    private readonly Panel _previewArea;
    private readonly Image _preview;
    private readonly Button _confirm;
    private readonly Button _clipsFolder;
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();
    private ModelImportViewModel? _viewModel;
    private WriteableBitmap? _bitmap;
    private Point? _lastPointer;

    public ModelImportView()
    {
        AvaloniaXamlLoader.Load(this);
        _previewArea = this.GetControl<Panel>("PreviewArea");
        _preview = this.GetControl<Image>("Preview");
        _confirm = this.GetControl<Button>("ConfirmButton");
        _clipsFolder = this.GetControl<Button>("ClipsFolderButton");
        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += HandleTick;
        _previewArea.PointerPressed += HandlePreviewPressed;
        _previewArea.PointerMoved += HandlePreviewMoved;
        _previewArea.PointerReleased += HandlePreviewReleased;
        AddHandler(KeyDownEvent, HandleEnterBeforeButtons, RoutingStrategies.Tunnel);
        KeyDown += HandleKeyDown;
    }

    /// <summary>Takes Escape as Cancel and Enter as Import, for the keys pressed where the popup's models are, such as their tiles.</summary>
    public static bool HandleKey(ModelImportViewModel popup, Key key)
    {
        switch (key)
        {
            case Key.Escape:
                popup.CancelCommand.Execute(null);
                return true;
            case Key.Enter:
                popup.ConfirmCommand.Execute(null);
                return true;
            default:
                return false;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= HandleViewModelChanged;
        }

        _viewModel = DataContext as ModelImportViewModel;
        _preview.Source = null;
        _bitmap?.Dispose();
        _bitmap = null;
        if (_viewModel is null)
        {
            _timer.Stop();
            return;
        }

        _viewModel.PropertyChanged += HandleViewModelChanged;
        _clock.Restart();
        _timer.Start();
        Dispatcher.UIThread.Post(() => _confirm.Focus(), DispatcherPriority.Loaded);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    private void HandleTick(object? sender, EventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        double seconds = Math.Min(_clock.Elapsed.TotalSeconds, MostSecondsATick);
        _clock.Restart();
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        Size area = _previewArea.Bounds.Size;
        int width = (int)(area.Width * scaling);
        int height = (int)(area.Height * scaling);
        _viewModel.Tick((float)seconds, width, height);
    }

    private void HandleViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ModelImportViewModel.PreviewPixels))
        {
            ShowPreview();
        }
    }

    /// <summary>Copies the preview's pixels into the bitmap, made again only when the preview's size changes; none clears it.</summary>
    private void ShowPreview()
    {
        if (_viewModel?.PreviewPixels is not { } pixels)
        {
            _preview.Source = null;
            _bitmap?.Dispose();
            _bitmap = null;
            return;
        }

        (int width, int height) = _viewModel.PreviewSize;
        if (pixels.Length < width * height * 4)
        {
            return;
        }

        if (_bitmap is null || _bitmap.PixelSize.Width != width || _bitmap.PixelSize.Height != height)
        {
            WriteableBitmap? old = _bitmap;
            PixelSize size = new(width, height);
            Vector dpi = new(96, 96);
            _bitmap = new WriteableBitmap(size, dpi, PixelFormats.Rgba8888, AlphaFormat.Unpremul);
            _preview.Source = _bitmap;
            old?.Dispose();
        }

        using (ILockedFramebuffer frame = _bitmap.Lock())
        {
            int rowBytes = width * 4;
            for (int y = 0; y < height; y++)
            {
                nint row = frame.Address + (y * frame.RowBytes);
                Marshal.Copy(pixels, y * rowBytes, row, rowBytes);
            }
        }

        _preview.InvalidateVisual();
    }

    private void HandlePreviewPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_previewArea).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _lastPointer = e.GetPosition(_previewArea);
        e.Pointer.Capture(_previewArea);
    }

    /// <summary>A drag across turns the camera about the model, and up and down raises or lowers it, as the viewport orbits.</summary>
    private void HandlePreviewMoved(object? sender, PointerEventArgs e)
    {
        if (_lastPointer is not { } last || _viewModel is null)
        {
            return;
        }

        Point position = e.GetPosition(_previewArea);
        Point moved = position - last;
        _lastPointer = position;
        _viewModel.Orbit((float)(-moved.X * RadiansPerPixel), (float)(-moved.Y * RadiansPerPixel));
    }

    private void HandlePreviewReleased(object? sender, PointerReleasedEventArgs e)
    {
        _lastPointer = null;
        e.Pointer.Capture(null);
    }

    /// <summary>
    /// Takes Enter as Import before a focused button takes it as a click; a field or an open list takes it first, and Enter goes
    /// on to Import when they leave it.
    /// </summary>
    private void HandleEnterBeforeButtons(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null || e.Key != Key.Enter || e.Source is not Button)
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

    /// <summary>A folder clicked closes the list with it chosen; the arrow keys choose as they go.</summary>
    private void HandleClipsFolderTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Visual tapped || tapped.FindAncestorOfType<ListBoxItem>(includeSelf: true) is null)
        {
            return;
        }

        _clipsFolder.Flyout?.Hide();
    }

    /// <summary>Enter closes the folders with the one chosen, rather than importing.</summary>
    private void HandleClipsFolderKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        _clipsFolder.Flyout?.Hide();
        e.Handled = true;
    }
}
