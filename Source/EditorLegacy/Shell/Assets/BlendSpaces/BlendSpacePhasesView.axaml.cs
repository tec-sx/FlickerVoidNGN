using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace FlickerVoid.EditorLegacy.Assets.BlendSpaces;

/// <summary>Shows a <see cref="BlendSpacePhasesViewModel"/>: the transport and the examples' phase lanes.</summary>
public sealed partial class BlendSpacePhasesView : UserControl
{
    public BlendSpacePhasesView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
