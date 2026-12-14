using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// Shows the <see cref="ClipPickerViewModel"/>, afresh each time it opens; the path of a clip clicked is <see cref="Picked"/> as the tap
/// goes on to whoever holds the picker.
/// </summary>
public sealed partial class ClipPickerView : UserControl
{
    public ClipPickerView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>The path of the clip clicked last, or null.</summary>
    public string? Picked { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Picked = null;
        (DataContext as ClipPickerViewModel)?.Reset();
        this.GetControl<TextBox>("Search").Focus();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (DataContext is ClipPickerViewModel picker)
        {
            picker.Hovered = null;
        }
    }

    private void HandleRowEntered(object? sender, PointerEventArgs e)
    {
        if (DataContext is ClipPickerViewModel picker && sender is Control { DataContext: ClipPickerRow row })
        {
            picker.Hovered = row;
        }
    }

    private void HandleListExited(object? sender, PointerEventArgs e)
    {
        if (DataContext is ClipPickerViewModel picker)
        {
            picker.Hovered = null;
        }
    }

    private void HandleClipTapped(object? sender, TappedEventArgs e)
    {
        ClipPickerRow? row = (sender as ListBox)?.SelectedItem as ClipPickerRow;
        Picked = row?.Path;
    }
}
