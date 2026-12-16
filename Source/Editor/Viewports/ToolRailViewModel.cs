using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Gizmos;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The vertical tool rail on the viewport's left edge, one component for every view: it lists the tools of what is being edited in
/// groups, lit while chosen or while their key is held. The select, move, rotate and scale tools come first everywhere; the kits'
/// editors add their own groups after them.
/// </summary>
public sealed partial class ToolRailViewModel : ObservableObject
{
    private readonly ViewportViewModel _viewport;

    public ToolRailViewModel(ViewportViewModel viewport)
    {
        _viewport = viewport;
        viewport.PropertyChanged += HandleViewportChanged;
        Groups = Build();
    }

    /// <summary>The tools in groups, a hairline between each two.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ToolGroup> Groups { get; private set; }

    public void Refresh()
    {
        Groups = Build();
    }

    private IReadOnlyList<ToolGroup> Build()
    {
        GizmoMode mode = _viewport.GizmoMode;
        List<ToolGroup> groups =
        [
            new ToolGroup(
            [
                new ToolItem("Select", "Q", nameof(LucideIcons.Select), () => _viewport.GizmoMode = GizmoMode.Select, mode == GizmoMode.Select),
                new ToolItem("Move", "W", nameof(LucideIcons.Move), () => _viewport.GizmoMode = GizmoMode.Move, mode == GizmoMode.Move),
                new ToolItem("Rotate", "E", nameof(LucideIcons.Rotate), () => _viewport.GizmoMode = GizmoMode.Rotate, mode == GizmoMode.Rotate),
                new ToolItem("Scale", "R", nameof(LucideIcons.Scale), () => _viewport.GizmoMode = GizmoMode.Scale, mode == GizmoMode.Scale),
            ], false),
        ];
        return groups;
    }

    private void HandleViewportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewportViewModel.GizmoMode))
        {
            Refresh();
        }
    }
}
