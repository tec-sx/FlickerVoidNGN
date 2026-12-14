using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

using FlickerVoid.EditorLegacy.Controls.Lists;

namespace FlickerVoid.EditorLegacy.Assets.Clips;

/// <summary>Shows the Compression dock's chosen preset in the Preset tab; Add mask offers the skeletons' masks or a name typed.</summary>
public sealed partial class CompressionPresetView : UserControl
{
    private readonly RowList _masks;
    private readonly RowList _appliesTo;
    private readonly TextBox _maskName;

    public CompressionPresetView()
    {
        AvaloniaXamlLoader.Load(this);
        _masks = this.GetControl<RowList>("Masks");
        _appliesTo = this.GetControl<RowList>("AppliesTo");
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
        _masks.AddFlyout?.Hide();
    }

    private void HandleAppliesToKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || sender is not TextBox { Text: { Length: > 0 } entry } box)
        {
            return;
        }

        Preset?.AddAppliesToCommand.Execute(entry.Trim());
        box.Text = "";
        _appliesTo.AddFlyout?.Hide();
        e.Handled = true;
    }
}
