using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>Shows a <see cref="CharacterExplorerViewModel"/>: the character's animations by folder.</summary>
public sealed partial class CharacterExplorerView : UserControl
{
    public CharacterExplorerView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
