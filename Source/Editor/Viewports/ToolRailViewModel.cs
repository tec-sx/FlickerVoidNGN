using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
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
        viewport.MeshTools.PropertyChanged += HandleToolsChanged;
        viewport.Tools.Bindings.Changed += Refresh;
        Groups = Build();
    }

    /// <summary>The key of a binding as the rail's tips show it, or null for none.</summary>
    private string? GetGesture(string id)
    {
        KeyBinding? binding = _viewport.Tools.Bindings.Get(id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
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
                new ToolItem("Select", GetGesture(ViewportBindings.Select), nameof(LucideIcons.Select), () => _viewport.GizmoMode = GizmoMode.Select, mode == GizmoMode.Select),
                new ToolItem("Move", GetGesture(ViewportBindings.Move), nameof(LucideIcons.Move), () => _viewport.GizmoMode = GizmoMode.Move, mode == GizmoMode.Move),
                new ToolItem("Rotate", GetGesture(ViewportBindings.Rotate), nameof(LucideIcons.Rotate), () => _viewport.GizmoMode = GizmoMode.Rotate, mode == GizmoMode.Rotate),
                new ToolItem("Scale", GetGesture(ViewportBindings.Scale), nameof(LucideIcons.Scale), () => _viewport.GizmoMode = GizmoMode.Scale, mode == GizmoMode.Scale),
            ], false),
        ];
        MeshToolsViewModel tools = _viewport.MeshTools;
        if (tools.IsMeshMode)
        {
            AddMeshGroups(groups, tools);
            return groups;
        }

        if (_viewport.IsGreybox)
        {
            AddGreyboxGroup(groups);
        }

        return groups;
    }

    /// <summary>The entered solid's tools, as the old editor's mesh mode had them, then the mirror switch.</summary>
    private void AddMeshGroups(List<ToolGroup> groups, MeshToolsViewModel tools)
    {
        MeshDragTool? active = tools.ActiveTool;
        List<ToolItem> shaping = new List<ToolItem>();
        shaping.Add(new ToolItem("Extrude", GetGesture(ViewportBindings.Extrude), nameof(LucideIcons.Extrude), tools.DragExtrude, active == MeshDragTool.Extrude));
        shaping.Add(new ToolItem("Inset", GetGesture(ViewportBindings.Inset), nameof(LucideIcons.Inset), tools.DragInset, active == MeshDragTool.Inset));
        shaping.Add(new ToolItem("Bevel", GetGesture(ViewportBindings.Bevel), nameof(LucideIcons.Bevel), tools.DragBevel, active == MeshDragTool.Bevel));
        shaping.Add(new ToolItem("Loop cut", GetGesture(ViewportBindings.LoopCut), nameof(LucideIcons.LoopCut), tools.LoopCut, false));
        groups.Add(new ToolGroup(shaping, true));
        List<ToolItem> switches = new List<ToolItem>();
        switches.Add(new ToolItem("Mirror", GetGesture(ViewportBindings.Mirror), nameof(LucideIcons.Mirror), tools.ToggleMirror, tools.Mirror));
        groups.Add(new ToolGroup(switches, true));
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

    private void HandleToolsChanged(object? sender, PropertyChangedEventArgs e)
    {
        string? name = e.PropertyName;
        if (name == nameof(MeshToolsViewModel.IsMeshMode) || name == nameof(MeshToolsViewModel.ActiveTool) || name == nameof(MeshToolsViewModel.Mirror))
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
