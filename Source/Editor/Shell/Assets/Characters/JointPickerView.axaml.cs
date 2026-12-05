using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// Shows the <see cref="JointPickerViewModel"/>, afresh each time it opens; a joint clicked is <see cref="Picked"/> as the tap goes
/// on to whoever holds the picker.
/// </summary>
public sealed partial class JointPickerView : UserControl
{
    public JointPickerView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>The joint clicked last, or null.</summary>
    public string? Picked { get; private set; }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Picked = null;
        (DataContext as JointPickerViewModel)?.Reset();
        this.GetControl<TextBox>("Search").Focus();
    }

    private void HandleJointTapped(object? sender, TappedEventArgs e)
    {
        Picked = (sender as ListBox)?.SelectedItem as string;
    }
}
