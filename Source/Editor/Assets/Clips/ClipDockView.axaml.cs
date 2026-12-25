using Avalonia.Controls;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Controls.Timelines;

namespace Straylight.Editor.Assets.Clips;

/// <summary>Shows a <see cref="ClipDockViewModel"/>: the transport and the clip's lanes.</summary>
public sealed partial class ClipDockView : UserControl
{
    static ClipDockView()
    {
        TimelinePainters.Register(ClipDockViewModel.CurveKind, new CurvePainter());
    }

    public ClipDockView()
    {
        AvaloniaXamlLoader.Load(this);
    }
}
