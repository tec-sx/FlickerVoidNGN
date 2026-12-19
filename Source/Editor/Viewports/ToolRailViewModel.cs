using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Tools;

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
        if (_viewport.IsGreybox)
        {
            AddGreyboxGroup(groups);
        }

        return groups;
    }

    /// <summary>The shapes the tools put on the rail, each added at the camera's pivot.</summary>
    private void AddGreyboxGroup(List<ToolGroup> groups)
    {
        List<ToolItem> items = new List<ToolItem>();
        IReadOnlyList<AddEntry> entries = _viewport.Tools.Entries;
        for (int index = 0; index < entries.Count; index++)
        {
            AddEntry entry = entries[index];
            if (!entry.OnRail)
            {
                continue;
            }

            RailShape shape = new RailShape(_viewport, entry);
            Action run = shape.Run;
            string icon = entry.Icon ?? nameof(LucideIcons.Cube);
            items.Add(new ToolItem(entry.Name, entry.Gesture, icon, run, false));
        }

        if (items.Count > 0)
        {
            groups.Add(new ToolGroup(items, true));
        }
    }

    private void HandleViewportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewportViewModel.GizmoMode) || e.PropertyName == nameof(ViewportViewModel.IsGreybox))
        {
            Refresh();
        }
    }

    /// <summary>A shape on the rail: a click adds it at the camera's pivot.</summary>
    private sealed class RailShape
    {
        private readonly ViewportViewModel _viewport;
        private readonly AddEntry _entry;

        public RailShape(ViewportViewModel viewport, AddEntry entry)
        {
            _viewport = viewport;
            _entry = entry;
        }

        public void Run()
        {
            System.Numerics.Vector3 point = _viewport.GetPivotGround();
            _viewport.AddShape(_entry, point);
        }
    }
}
