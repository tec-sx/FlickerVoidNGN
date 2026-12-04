using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

using FlickerVoid.Editor.Assets.Characters;

namespace FlickerVoid.Editor.Assets.BlendSpaces;

/// <summary>Shows the Character Tool's blend space in the Blend space tab; Add example places the clip picked at the cursor.</summary>
public sealed partial class BlendSpaceToolView : UserControl
{
    private readonly Button _addExample;

    public BlendSpaceToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _addExample = this.GetControl<Button>("AddExample");
    }

    private void HandleExampleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not CharacterToolViewModel { BlendSpace: { } space } || sender is not ClipPickerView { Picked: string path })
        {
            return;
        }

        space.AddExampleAtCursor(path);
        _addExample.Flyout?.Hide();
    }
}
