using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Clips;

/// <summary>Shows the Compression dock's chosen preset in the Preset tab; Add mask offers the skeletons' masks or a name typed.</summary>
public sealed partial class CompressionPresetView : UserControl
{
    private readonly Button _addMask;
    private readonly TextBox _maskName;

    public CompressionPresetView()
    {
        AvaloniaXamlLoader.Load(this);
        _addMask = this.GetControl<Button>("AddMask");
        _maskName = this.GetControl<TextBox>("MaskName");
    }

    private CompressionPresetViewModel? Preset => (DataContext as ClipCompressionViewModel)?.Preset;

    private void HandleMaskChosen(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: string mask })
        {
            AddChosenMask(mask);
        }
    }

    private void HandleMaskKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || _maskName.Text is not { Length: > 0 } name)
        {
            return;
        }

        AddChosenMask(name.Trim());
        _maskName.Text = "";
        e.Handled = true;
    }

    private void AddChosenMask(string mask)
    {
        Preset?.AddMaskCommand.Execute(mask);
        _addMask.Flyout?.Hide();
    }

    private void HandleAppliesToKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox { Text: { Length: > 0 } entry } box)
        {
            return;
        }

        Preset?.AddAppliesToCommand.Execute(entry.Trim());
        box.Text = "";
        e.Handled = true;
    }
}
