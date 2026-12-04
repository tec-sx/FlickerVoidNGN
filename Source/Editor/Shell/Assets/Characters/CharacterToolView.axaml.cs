using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>Shows a <see cref="CharacterToolViewModel"/>'s Character tab.</summary>
public sealed partial class CharacterToolView : UserControl
{
    public CharacterToolView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
