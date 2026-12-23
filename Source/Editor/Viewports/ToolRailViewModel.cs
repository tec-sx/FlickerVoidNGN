using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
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
        Core.Architect.ArchitectMode? architect = _viewport.Architect;
        if (architect is not null)
        {
            return BuildArchitect(architect);
        }

        CreationStage? creation = _viewport.Creation;
        if (creation is not null && _viewport.Creator is null)
        {
            return BuildCreation(creation);
        }

        // While a building is drawn its own entry is the one lit.
        GizmoMode mode = _viewport.GizmoMode;
        bool drawing = _viewport.IsDrawingBuilding;
        List<ToolGroup> groups =
        [
            new ToolGroup(
            [
                new ToolItem("Select", GetGesture(ViewportBindings.Select), nameof(LucideIcons.Select), () => _viewport.GizmoMode = GizmoMode.Select, !drawing && mode == GizmoMode.Select),
                new ToolItem("Move", GetGesture(ViewportBindings.Move), nameof(LucideIcons.Move), () => _viewport.GizmoMode = GizmoMode.Move, !drawing && mode == GizmoMode.Move),
                new ToolItem("Rotate", GetGesture(ViewportBindings.Rotate), nameof(LucideIcons.Rotate), () => _viewport.GizmoMode = GizmoMode.Rotate, !drawing && mode == GizmoMode.Rotate),
                new ToolItem("Scale", GetGesture(ViewportBindings.Scale), nameof(LucideIcons.Scale), () => _viewport.GizmoMode = GizmoMode.Scale, !drawing && mode == GizmoMode.Scale),
            ], false),
        ];
        MeshToolsViewModel tools = _viewport.MeshTools;
        if (tools.IsMeshMode)
        {
            AddMeshGroups(groups, tools);
            return groups;
        }

        if (_viewport.IsLandscape && !_viewport.IsCreating)
        {
            return BuildLandscape(_viewport.Landscape);
        }

        if (_viewport.IsGreybox)
        {
            AddGreyboxGroup(groups);
        }

        return groups;
    }

    /// <summary>A creation's own tools, a group after each line; none for one whose handles are always there.</summary>
    private static IReadOnlyList<ToolGroup> BuildCreation(CreationStage creation)
    {
        List<ToolGroup> groups = new List<ToolGroup>();
        List<ToolItem> items = new List<ToolItem>();
        bool hasLine = false;
        IReadOnlyList<CreationTool> tools = creation.Tools;
        for (int i = 0; i < tools.Count; i++)
        {
            if (tools[i].HasLine && items.Count > 0)
            {
                groups.Add(new ToolGroup(items, hasLine));
                items = new List<ToolItem>();
                hasLine = true;
            }

            CreationRailTool taken = new CreationRailTool(creation, i);
            Action run = taken.Run;
            items.Add(new ToolItem(tools[i].Name, tools[i].Key, tools[i].Icon, run, tools[i].IsActive));
        }

        if (items.Count > 0)
        {
            groups.Add(new ToolGroup(items, hasLine));
        }

        return groups;
    }

    /// <summary>
    /// The entered solid's tools, as the old editor's mesh mode had them, then the weld and the mirror and X-ray switches. A tool chosen
    /// here waits for a click on what it works on; while one waits for Apply the others are greyed out.
    /// </summary>
    private void AddMeshGroups(List<ToolGroup> groups, MeshToolsViewModel tools)
    {
        List<ToolItem> shaping = new List<ToolItem>();
        shaping.Add(CreateMeshItem(tools, "Extrude", ViewportBindings.Extrude, nameof(LucideIcons.Extrude), tools.ArmExtrude, MeshDragTool.Extrude));
        shaping.Add(CreateMeshItem(tools, "Inset", ViewportBindings.Inset, nameof(LucideIcons.Inset), tools.ArmInset, MeshDragTool.Inset));
        shaping.Add(CreateMeshItem(tools, "Bevel", ViewportBindings.Bevel, nameof(LucideIcons.Bevel), tools.ArmBevel, MeshDragTool.Bevel));
        shaping.Add(CreateMeshItem(tools, "Loop cut", ViewportBindings.LoopCut, nameof(LucideIcons.LoopCut), tools.ArmLoopCut, MeshDragTool.LoopCut));
        shaping.Add(CreateMeshItem(tools, "Merge", ViewportBindings.Weld, nameof(LucideIcons.Weld), tools.OpenMergeMenu, MeshDragTool.Weld));
        groups.Add(new ToolGroup(shaping, true));
        List<ToolItem> switches = new List<ToolItem>();
        ToolItem mirror = new ToolItem("Mirror", GetGesture(ViewportBindings.Mirror), nameof(LucideIcons.Mirror), tools.ToggleMirror, tools.Mirror);
        mirror.IsEnabled = !tools.IsConfirming;
        switches.Add(mirror);
        ToolItem seeThrough = new ToolItem("X-ray", GetGesture(ViewportBindings.SeeThrough), nameof(LucideIcons.Scan), tools.ToggleSeeThrough, tools.SeeThrough);
        switches.Add(seeThrough);
        groups.Add(new ToolGroup(switches, true));
    }

    private ToolItem CreateMeshItem(MeshToolsViewModel tools, string name, string binding, string icon, Action run, MeshDragTool tool)
    {
        bool isActive = tools.ActiveTool == tool || tools.Armed == tool;
        ToolItem item = new ToolItem(name, GetGesture(binding), icon, run, isActive);
        item.IsEnabled = !tools.IsConfirming || tools.ActiveTool == tool;
        return item;
    }

    /// <summary>The Landscape mode's: Select, then a button for each group, which takes the tool last in hand of it.</summary>
    private IReadOnlyList<ToolGroup> BuildLandscape(LandscapeMode landscape)
    {
        List<ToolGroup> groups = new List<ToolGroup>();
        List<ToolItem> select = new List<ToolItem>();
        Action putDown = PutDownTool;
        select.Add(new ToolItem("Select", "Esc", nameof(LucideIcons.Select), putDown, landscape.Tool is null));
        groups.Add(new ToolGroup(select, false));
        List<ToolItem> items = new List<ToolItem>();
        IReadOnlyList<LandscapeGroup> found = landscape.Tools.Groups;
        for (int i = 0; i < found.Count; i++)
        {
            LandscapeRailGroup taken = new LandscapeRailGroup(_viewport, found[i]);
            Action run = taken.Run;
            bool isActive = landscape.Tool is not null && landscape.Group == found[i];
            items.Add(new ToolItem(found[i].Name, null, found[i].Icon, run, isActive));
        }

        groups.Add(new ToolGroup(items, true));
        return groups;
    }

    private void PutDownTool()
    {
        _viewport.TakeLandscapeTool(null);
        Refresh();
    }

    /// <summary>The tools inside a building, in place of the gizmo's: picking and changing the plan, then adding to it.</summary>
    private IReadOnlyList<ToolGroup> BuildArchitect(Core.Architect.ArchitectMode architect)
    {
        List<ToolGroup> groups = new List<ToolGroup>();
        List<ToolItem> changing = new List<ToolItem>();
        changing.Add(CreateArchitectItem(architect, "Select", Core.Architect.ArchitectTools.Select, nameof(LucideIcons.Select), Core.Architect.ArchitectToolType.Select));
        changing.Add(CreateArchitectItem(architect, "Push wall", Core.Architect.ArchitectTools.PushWall, nameof(LucideIcons.PushWall), Core.Architect.ArchitectToolType.PushWall));
        changing.Add(CreateArchitectItem(architect, "Move corner", Core.Architect.ArchitectTools.MoveCorner, nameof(LucideIcons.MoveCorner), Core.Architect.ArchitectToolType.MoveCorner));
        changing.Add(CreateArchitectItem(architect, "Split wall", Core.Architect.ArchitectTools.SplitWall, nameof(LucideIcons.SplitWall), Core.Architect.ArchitectToolType.SplitWall));
        changing.Add(CreateArchitectItem(architect, "Arc", Core.Architect.ArchitectTools.Arc, nameof(LucideIcons.BendWall), Core.Architect.ArchitectToolType.Arc));
        groups.Add(new ToolGroup(changing, false));
        List<ToolItem> adding = new List<ToolItem>();
        adding.Add(CreateArchitectItem(architect, "Wall", Core.Architect.ArchitectTools.Wall, nameof(LucideIcons.DrawWall), Core.Architect.ArchitectToolType.Wall));
        adding.Add(CreateArchitectItem(architect, "Room", Core.Architect.ArchitectTools.Room, nameof(LucideIcons.Room), Core.Architect.ArchitectToolType.Room));
        adding.Add(CreateArchitectItem(architect, "Pillar", Core.Architect.ArchitectTools.Pillar, nameof(LucideIcons.Pillar), Core.Architect.ArchitectToolType.Pillar));
        adding.Add(CreateArchitectItem(architect, "Opening", Core.Architect.ArchitectTools.Opening, nameof(LucideIcons.CutOpening), Core.Architect.ArchitectToolType.Opening));
        adding.Add(CreateArchitectItem(architect, "Door or window", Core.Architect.ArchitectTools.Fitting, nameof(LucideIcons.PlaceFitting), Core.Architect.ArchitectToolType.Fitting));
        adding.Add(CreateArchitectItem(architect, "Stairs", Core.Architect.ArchitectTools.Stairs, nameof(LucideIcons.Steps), Core.Architect.ArchitectToolType.Stairs));
        adding.Add(CreateArchitectItem(architect, "Elevator", Core.Architect.ArchitectTools.Elevator, nameof(LucideIcons.Elevator), Core.Architect.ArchitectToolType.Elevator));
        adding.Add(CreateArchitectItem(architect, "Hole in the floor", Core.Architect.ArchitectTools.Hole, nameof(LucideIcons.GroundHole), Core.Architect.ArchitectToolType.Hole));
        adding.Add(CreateArchitectItem(architect, "Roof", Core.Architect.ArchitectTools.Roof, nameof(LucideIcons.Roof), Core.Architect.ArchitectToolType.Roof));
        groups.Add(new ToolGroup(adding, true));
        return groups;
    }

    private ToolItem CreateArchitectItem(Core.Architect.ArchitectMode architect, string name, string binding, string icon, Core.Architect.ArchitectToolType tool)
    {
        ArchitectRailTool chosen = new ArchitectRailTool(_viewport, tool);
        Action run = chosen.Run;
        return new ToolItem(name, GetGesture(binding), icon, run, architect.Tool == tool);
    }

    /// <summary>The shapes the tools put on the rail, each added at the camera's pivot.</summary>
    private void AddGreyboxGroup(List<ToolGroup> groups)
    {
        List<ToolItem> items = new List<ToolItem>();
        IReadOnlyList<AddEntry> entries = _viewport.Tools.Entries;
        for (int index = 0; index < entries.Count; index++)
        {
            AddEntry entry = entries[index];
            if (!entry.OnRail || !_viewport.IsOffered(entry))
            {
                continue;
            }

            RailShape shape = new RailShape(_viewport, entry);
            Action run = shape.Run;
            string icon = entry.Icon ?? nameof(LucideIcons.Cube);
            bool drawing = entry.Draws is not null && _viewport.IsDrawingBuilding;
            items.Add(new ToolItem(entry.Name, entry.Gesture, icon, run, drawing));
        }

        if (items.Count > 0)
        {
            groups.Add(new ToolGroup(items, true));
        }
    }

    private void HandleViewportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewportViewModel.GizmoMode) || e.PropertyName == nameof(ViewportViewModel.ModeType))
        {
            Refresh();
        }
    }

    private void HandleToolsChanged(object? sender, PropertyChangedEventArgs e)
    {
        string? name = e.PropertyName;
        bool mesh = name == nameof(MeshToolsViewModel.IsMeshMode) || name == nameof(MeshToolsViewModel.ActiveTool) || name == nameof(MeshToolsViewModel.Mirror);
        if (mesh)
        {
            Refresh();
        }
    }

    /// <summary>A tool of the creation's stage on the rail.</summary>
    private sealed class CreationRailTool
    {
        private readonly CreationStage _stage;
        private readonly int _tool;

        public CreationRailTool(CreationStage stage, int tool)
        {
            _stage = stage;
            _tool = tool;
        }

        public void Run()
        {
            _stage.TakeTool(_tool);
        }
    }

    /// <summary>A group of the Landscape mode's tools on the rail.</summary>
    private sealed class LandscapeRailGroup
    {
        private readonly ViewportViewModel _viewport;
        private readonly LandscapeGroup _group;

        public LandscapeRailGroup(ViewportViewModel viewport, LandscapeGroup group)
        {
            _viewport = viewport;
            _group = group;
        }

        public void Run()
        {
            _viewport.TakeLandscapeTool(_group.LastTool);
            _viewport.ToolRail.Refresh();
        }
    }

    /// <summary>One of the Architect's tools on the rail: a click puts it in hand.</summary>
    private sealed class ArchitectRailTool
    {
        private readonly ViewportViewModel _viewport;
        private readonly Core.Architect.ArchitectToolType _tool;

        public ArchitectRailTool(ViewportViewModel viewport, Core.Architect.ArchitectToolType tool)
        {
            _viewport = viewport;
            _tool = tool;
        }

        public void Run()
        {
            _viewport.ArchitectTools.Choose(_tool);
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
