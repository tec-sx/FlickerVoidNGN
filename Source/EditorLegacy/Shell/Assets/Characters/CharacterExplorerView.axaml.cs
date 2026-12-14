using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>Shows a <see cref="CharacterToolViewModel"/>'s explorer: its animations, its skeleton or its parts.</summary>
public sealed partial class CharacterExplorerView : UserControl
{
    public CharacterExplorerView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
