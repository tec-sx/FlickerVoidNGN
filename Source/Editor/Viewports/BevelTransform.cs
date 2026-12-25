using System.Globalization;

using Avalonia.Data.Converters;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Viewports;

/// <summary>Shows the Inspector's transform only when it belongs to the shape being bevelled.</summary>
public sealed class BevelTransform : IMultiValueConverter
{
    public static BevelTransform Instance { get; } = new BevelTransform();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        MainWindowViewModel? window = values[0] as MainWindowViewModel;
        IReadOnlyList<ComponentViewModel>? components = values[1] as IReadOnlyList<ComponentViewModel>;
        if (window is null || components is null || values[2] is not true)
        {
            return null;
        }

        MeshMode? mesh = window.Viewport.Mesh;
        if (mesh is null || mesh.Entity != window.Viewport.Selection.Selected)
        {
            return null;
        }

        foreach (ComponentViewModel component in components)
        {
            if (component.Component == "transform")
            {
                return component;
            }
        }

        return null;
    }
}
