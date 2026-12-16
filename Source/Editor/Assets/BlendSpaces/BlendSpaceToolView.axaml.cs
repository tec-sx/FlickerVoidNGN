using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Controls.Lists;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.BlendSpaces;

/// <summary>Shows the Character Tool's blend space in the Blend space tab; Add example places the clip picked at the cursor.</summary>
public sealed partial class BlendSpaceToolView : UserControl
{
    private readonly RowList _examples;

    public BlendSpaceToolView()
    {
        AvaloniaXamlLoader.Load(this);
        _examples = this.GetControl<RowList>("Examples");
    }

    private void HandleExampleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not CharacterToolViewModel { BlendSpace: { } space } || sender is not ClipPickerView { Picked: string path })
        {
            return;
        }

        // An example plays a clip; a blend space is not one.
        if (!path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        space.AddExampleAtCursor(path);
        _examples.AddFlyout?.Hide();
    }
}
