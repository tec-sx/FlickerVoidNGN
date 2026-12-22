using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Menus;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Viewports;

/// <summary>The tool bar of the mesh mode: the element kind, the tools with their numbers and the mirror switch.</summary>
public sealed partial class MeshToolsViewModel : ObservableObject
{
    private readonly Func<MeshMode?> _creator;
    private readonly Action _leave;
    private readonly Action<string> _report;
    private readonly Action<string> _warn;
    private readonly KeyBindings _bindings;
    private readonly MeshTransformBar _transform = new();
    private Vector2 _pointer;
    private (int Width, int Height) _size = (1, 1);
    private Vector2 _dragFrom;
    private bool _dragSettled;
    private bool _dragWrites;
    private float _dragStart;
    private bool _arrowDragging;
    private bool _heldDrag;
    private Vector2 _arrowFrom;
    private float _arrowStart;

    public MeshToolsViewModel(Func<MeshMode?> creator, Action<string> report, Action<string> warn, Action leave, KeyBindings bindings)
    {
        _bindings = bindings;
        _creator = creator;
        _report = report;
        _warn = warn;
        _leave = leave;
    }

    /// <summary>Whether a tool waits for Apply or Cancel: a dragged mesh tool.</summary>
    public bool IsConfirming => IsDragging;

    /// <summary>What the pending tool works on and by how much, after its name on the confirm bar: "2 faces · 0.20 m".</summary>
    public string DragSummary
    {
        get
        {
            MeshMode? mesh = _creator();
            if (mesh is null || mesh.MeshDrag is null)
            {
                return string.Empty;
            }

            int count = mesh.DragCount;
            string noun = "faces";
            if (mesh.MeshDrag == MeshDragTool.Bevel)
            {
                noun = "edges";
            }
            else if (mesh.MeshDrag == MeshDragTool.Weld)
            {
                noun = "points";
            }
            else if (mesh.MeshDrag == MeshDragTool.LoopCut)
            {
                noun = "cuts";
            }

            if (count == 1)
            {
                noun = noun.Substring(0, noun.Length - 1);
            }

            return count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + noun + " · " + CursorText;
        }
    }

    /// <summary>The pending tool's amount, shown beside the mouse: "0.20 m".</summary>
    public string CursorText
    {
        get
        {
            MeshMode? mesh = _creator();
            if (mesh is null || mesh.MeshDrag is null)
            {
                return string.Empty;
            }

            float amount = mesh.DragAmount;
            string number = amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            if (mesh.MeshDrag == MeshDragTool.LoopCut)
            {
                return "slide " + number;
            }

            if (mesh.MeshDrag == MeshDragTool.Weld)
            {
                float millimetres = amount * 1000;
                return millimetres.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " mm";
            }

            return number + " m";
        }
    }

    /// <summary>Where the amount label stands, in the viewport's own units, just right of and above the mouse.</summary>
    public double CursorLeft { get; private set; }

    /// <summary>The top of the amount label, in the viewport's own units.</summary>
    public double CursorTop { get; private set; }

    /// <summary>Places the amount label beside the mouse for the frame; the mouse is in pixels, the label in the view's units.</summary>
    public void Place(double scaling)
    {
        double safe = Math.Max(scaling, 0.01);
        PlaceBox(safe);
        if (!IsDragging)
        {
            return;
        }

        double left = _pointer.X / safe + 16;
        double top = _pointer.Y / safe - 28;
        if (left == CursorLeft && top == CursorTop)
        {
            return;
        }

        CursorLeft = left;
        CursorTop = top;
        OnPropertyChanged(nameof(CursorLeft));
        OnPropertyChanged(nameof(CursorTop));
    }

    /// <summary>Whether a box drawn over the mesh is selecting what it holds.</summary>
    public bool IsBoxing { get; private set; }

    public double BoxLeft { get; private set; }

    public double BoxTop { get; private set; }

    public double BoxWidth { get; private set; }

    public double BoxHeight { get; private set; }

    // The box over the view as the mesh draws it, in the view's own units.
    private void PlaceBox(double scaling)
    {
        MeshMode? mesh = _creator();
        bool boxing = mesh is not null && mesh.IsBoxing;
        if (!boxing)
        {
            if (IsBoxing)
            {
                IsBoxing = false;
                OnPropertyChanged(nameof(IsBoxing));
            }

            return;
        }

        Vector2 min = Vector2.Min(mesh!.BoxFrom, mesh.BoxTo);
        Vector2 max = Vector2.Max(mesh.BoxFrom, mesh.BoxTo);
        BoxLeft = min.X / scaling;
        BoxTop = min.Y / scaling;
        BoxWidth = (max.X - min.X) / scaling;
        BoxHeight = (max.Y - min.Y) / scaling;
        IsBoxing = true;
        OnPropertyChanged(nameof(IsBoxing));
        OnPropertyChanged(nameof(BoxLeft));
        OnPropertyChanged(nameof(BoxTop));
        OnPropertyChanged(nameof(BoxWidth));
        OnPropertyChanged(nameof(BoxHeight));
    }

    [ObservableProperty]
    public partial double Amount { get; set; } = 0.25;

    /// <summary>Merge by Distance's distance: points of the selection this close or closer are joined.</summary>
    [ObservableProperty]
    public partial double Distance { get; set; } = MeshMerge.DefaultDistance;

    /// <summary>Whether Merge by Distance also joins the selected points onto unselected ones near them.</summary>
    [ObservableProperty]
    public partial bool MergeUnselected { get; set; }

    /// <summary>Whether Merge by Distance moves what it joins to their middle, else keeps the point nearest it where it is.</summary>
    [ObservableProperty]
    public partial bool MergeCentroid { get; set; } = true;

    /// <summary>Raised with a menu to open at the mouse, such as Merge's (M).</summary>
    public event Action<IReadOnlyList<MenuChoice>>? MenuRequested;

    /// <summary>The distance within which a loop cut's new points weld to the nearest old one; 0 welds none.</summary>
    [ObservableProperty]
    public partial double WeldDistance { get; set; }

    [ObservableProperty]
    public partial double Thickness { get; set; } = 0.1;

    private double _rows = 1;

    public double Rows
    {
        get { return _rows; }
        set
        {
            double whole = Math.Round(value, MidpointRounding.AwayFromZero);
            double rows = Math.Clamp(whole, 1, 8);
            if (SetProperty(ref _rows, rows))
            {
                RefreshDragOptions();
                OnPropertyChanged(nameof(Profile));
            }
        }
    }

    [ObservableProperty]
    public partial double Cuts { get; set; } = 1;

    [ObservableProperty]
    public partial double Slide { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProfileIndex), nameof(Profile))]
    public partial bool Round { get; set; }

    public int ProfileIndex
    {
        get { return Round ? 0 : 1; }
        set
        {
            if (value == 0 || value == 1)
            {
                Round = value == 0;
            }
        }
    }

    public BevelProfile Profile
    {
        get { return new BevelProfile(Thickness, (int)Rows, Round); }
    }

    public double TransformX
    {
        get => _transform.Values.X;
        set => SetTransform(_transform.Values with { X = (float)value });
    }

    public double TransformY
    {
        get => _transform.Values.Y;
        set => SetTransform(_transform.Values with { Y = (float)value });
    }

    public double TransformZ
    {
        get => _transform.Values.Z;
        set => SetTransform(_transform.Values with { Z = (float)value });
    }

    public MeshTransformTool TransformTool
    {
        get => _transform.Tool;
        set
        {
            _transform.Tool = value;
            NotifyTransform();
        }
    }

    /// <summary>Whether a creator is open, which shows the Edit mesh button.</summary>
    public bool IsCreating => _creator() is not null;

    public bool IsMeshMode => _creator() is not null;

    public MeshElement Element
    {
        get => _creator()?.MeshSelection?.Element ?? MeshElement.Point;
        set
        {
            _creator()?.MeshSelection?.SetElement(value);
            Refresh();
        }
    }

    public bool IsPoint
    {
        get => Element == MeshElement.Point;
        set => SetElement(value, MeshElement.Point);
    }

    public bool IsEdge
    {
        get => Element == MeshElement.Edge;
        set => SetElement(value, MeshElement.Edge);
    }

    public bool IsFace
    {
        get => Element == MeshElement.Face;
        set => SetElement(value, MeshElement.Face);
    }

    public int TransformToolIndex
    {
        get => (int)TransformTool;
        set => TransformTool = (MeshTransformTool)value;
    }

    public bool Mirror
    {
        get => _creator()?.Mirror == true;
        set
        {
            MeshMode? mesh = _creator();
            if (mesh is not null)
            {
                mesh.Mirror = value;
            }

            Refresh();
        }
    }

    /// <summary>The tool whose result waits for Apply, or null.</summary>
    public MeshDragTool? ActiveTool => _creator()?.MeshDrag;

    /// <summary>The tool chosen on the rail and waiting for a click on what it works on, or null.</summary>
    public MeshDragTool? Armed => _creator()?.Armed;

    /// <summary>Whether the element kind can be chosen: not while a tool waits for Apply or Cancel.</summary>
    public bool CanChoose => IsMeshMode && !IsConfirming;

    /// <summary>The mouse's look over the view: a cross while a tool on the rail waits for its click.</summary>
    public bool ShowsToolCursor => Armed is not null && !IsConfirming;

    /// <summary>X-ray: the entered solid shown as its edges alone, and a box selecting what is behind too.</summary>
    public bool SeeThrough
    {
        get => _creator()?.SeeThrough == true;
        set
        {
            MeshMode? mesh = _creator();
            if (mesh is not null)
            {
                mesh.SeeThrough = value;
            }

            Refresh();
        }
    }

    /// <summary>Whether the Tool tab has something to show: the mesh is entered.</summary>
    public bool HasToolOptions => IsMeshMode;

    /// <summary>The Tool tab's heading: the tool in hand, or what the gizmo does when none is.</summary>
    public string ToolName
    {
        get
        {
            MeshDragTool? tool = ActiveTool;
            if (tool is null)
            {
                return "Selection";
            }

            return GetName(tool.Value);
        }
    }

    public bool ShowsAmount => ActiveTool == MeshDragTool.Extrude;

    public bool ShowsThickness => ActiveTool is MeshDragTool.Inset or MeshDragTool.Bevel;

    public bool ShowsBevel => ActiveTool == MeshDragTool.Bevel;

    public bool ShowsLoopCut => ActiveTool == MeshDragTool.LoopCut;

    public bool ShowsWeld => ActiveTool == MeshDragTool.Weld;

    /// <summary>The loop cut's key as bound, shown on its card.</summary>
    public string? LoopCutKey
    {
        get { return GetGesture(ViewportBindings.LoopCut); }
    }

    /// <summary>The keys that start the tools and X-ray as bound, for the loop cut card's hint.</summary>
    public string KeysHint
    {
        get
        {
            string tools = JoinKeys(ViewportBindings.Extrude, ViewportBindings.Inset, ViewportBindings.Bevel, ViewportBindings.LoopCut, ViewportBindings.Weld);
            string hint = "Double-click an edge for its loop, Shift adds; drag on empty space for a box";
            string? seeThrough = GetGesture(ViewportBindings.SeeThrough);
            if (seeThrough is not null)
            {
                hint = hint + ", " + seeThrough + " for X-ray";
            }

            hint = hint + ". ";
            if (tools.Length > 0)
            {
                hint = hint + tools + " start a tool at once, ";
            }

            return hint + "the rail's tools wait for a click; Enter applies and Escape cancels.";
        }
    }

    /// <summary>What the thickness is called for the held tool: an inset's thickness, a bevel's width.</summary>
    public string ThicknessName => ActiveTool == MeshDragTool.Inset ? "Thickness" : "Width";

    /// <summary>Whether no tool is held, so the options of the tools that act at once and the numeric transform show.</summary>
    public bool ShowsResting => IsMeshMode && ActiveTool is null;

    public void Refresh()
    {
        OnPropertyChanged(nameof(ActiveTool));
        OnPropertyChanged(nameof(IsConfirming));
        OnPropertyChanged(nameof(HasToolOptions));
        OnPropertyChanged(nameof(ToolName));
        OnPropertyChanged(nameof(ShowsAmount));
        OnPropertyChanged(nameof(ShowsThickness));
        OnPropertyChanged(nameof(ThicknessName));
        OnPropertyChanged(nameof(ShowsBevel));
        OnPropertyChanged(nameof(ShowsLoopCut));
        OnPropertyChanged(nameof(ShowsWeld));
        OnPropertyChanged(nameof(LoopCutKey));
        OnPropertyChanged(nameof(KeysHint));
        OnPropertyChanged(nameof(Armed));
        OnPropertyChanged(nameof(CanChoose));
        OnPropertyChanged(nameof(ShowsToolCursor));
        OnPropertyChanged(nameof(SeeThrough));
        OnPropertyChanged(nameof(ShowsResting));
        OnPropertyChanged(nameof(IsCreating));
        OnPropertyChanged(nameof(IsDragging));
        OnPropertyChanged(nameof(IsFollowing));
        OnPropertyChanged(nameof(IsMeshMode));
        OnPropertyChanged(nameof(Element));
        OnPropertyChanged(nameof(IsPoint));
        OnPropertyChanged(nameof(IsEdge));
        OnPropertyChanged(nameof(IsFace));
        OnPropertyChanged(nameof(Mirror));
        RefreshAmount();
    }

    private void RefreshAmount()
    {
        OnPropertyChanged(nameof(DragSummary));
        OnPropertyChanged(nameof(CursorText));
    }

    /// <summary>Whether a tool's amount is following the mouse.</summary>
    public bool IsDragging => _creator()?.MeshDrag is not null;

    /// <summary>Remembers where the mouse is, for the tools that act on what is under it, and sets a dragged tool's amount by how far up it moved.</summary>
    public void Point(Vector2 pixel, int width, int height)
    {
        _pointer = pixel;
        _size = (width, height);
        if (_creator() is not { MeshDrag: { } tool } creator)
        {
            return;
        }

        float amount;
        if (_arrowDragging)
        {
            amount = _arrowStart + creator.GetArrowAmount(_arrowFrom, pixel, width, height);
        }
        else if (_heldDrag)
        {
            amount = _dragStart + creator.GetMeshDragAmount(_dragFrom, pixel, height);
        }
        else if (_dragSettled)
        {
            return;
        }
        else
        {
            amount = _dragStart + creator.GetMeshDragAmount(_dragFrom, pixel, height);
        }

        if (tool != MeshDragTool.Extrude)
        {
            amount = MathF.Max(amount, 0);
        }

        creator.DragMesh(amount);
        RefreshAmount();
        _dragWrites = true;
        double shown = Math.Round(amount, 3);
        if (UsesThickness(tool))
        {
            Thickness = shown;
        }
        else if (tool == MeshDragTool.Weld)
        {
            Distance = shown;
        }
        else
        {
            Amount = shown;
        }

        _dragWrites = false;
    }

    /// <summary>A press on an extrude's arrow while it waits for Apply: the arrow then sets its amount until the button is let go. False when the press is elsewhere.</summary>
    public bool PressArrow(Vector2 pixel, int width, int height)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || !mesh.HitsArrow(pixel, width, height))
        {
            return false;
        }

        _arrowDragging = true;
        _arrowFrom = pixel;
        _arrowStart = mesh.DragAmount;
        _dragSettled = true;
        OnPropertyChanged(nameof(IsFollowing));
        return true;
    }

    /// <summary>The left button let go: the arrow stops setting the amount.</summary>
    public void Release()
    {
        _arrowDragging = false;
        _heldDrag = false;
    }

    /// <summary>
    /// Chooses a tool on the rail: it waits for a click on what it works on (a face, an edge for a bevel), showing what the click
    /// would do, and then starts there as its key would. Nothing while another tool waits for Apply.
    /// </summary>
    public void Arm(MeshDragTool tool)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || IsConfirming)
        {
            return;
        }

        if (mesh.Armed == tool)
        {
            Disarm();
            return;
        }

        mesh.Armed = tool;
        mesh.PreviewCuts = (int)Cuts;
        MeshElement element = MeshMode.GetArmedElement(tool);
        mesh.MeshSelection.SetElement(element);
        string what = "a face";
        if (tool == MeshDragTool.Bevel)
        {
            what = "an edge";
        }

        _report(GetName(tool) + ": click " + what + " to start; Escape puts the tool down.");
        Refresh();
    }

    /// <summary>Puts down the tool chosen on the rail; false when none was.</summary>
    public bool Disarm()
    {
        MeshMode? mesh = _creator();
        if (mesh is null || mesh.Armed is null)
        {
            return false;
        }

        mesh.Armed = null;
        Refresh();
        return true;
    }

    /// <summary>A click while a tool waits for one: on what the tool works on it starts there; false when the click is on nothing, so it selects as usual.</summary>
    public bool PressArmed(Vector2 pixel, int width, int height, bool additive)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || mesh.Armed is null || IsConfirming)
        {
            return false;
        }

        MeshDragTool tool = mesh.Armed.Value;
        MeshElement element = MeshMode.GetArmedElement(tool);
        MeshHit? hit = mesh.Pick(element, pixel, width, height);
        if (hit is null)
        {
            return false;
        }

        _pointer = pixel;
        _size = (width, height);
        if (tool == MeshDragTool.LoopCut)
        {
            BeginLoopCut(hit.Value.Edge);
            return true;
        }

        if (!IsSelected(mesh.MeshSelection, hit.Value))
        {
            mesh.MeshSelection.SetElement(element);
            mesh.MeshSelection.Select(hit, additive);
        }

        BeginDrag(tool);
        if (!IsDragging)
        {
            return true;
        }

        // A tool started by a click follows the held button and waits for Apply once it is let go; an extrude follows its arrow.
        _dragSettled = true;
        if (tool == MeshDragTool.Extrude)
        {
            _arrowDragging = true;
            _arrowFrom = pixel;
            _arrowStart = 0;
        }
        else
        {
            _heldDrag = true;
        }

        _report(GetName(tool) + ": drag to set it, then tune it in the Tool tab; Enter applies, Escape cancels.");
        OnPropertyChanged(nameof(IsFollowing));
        return true;
    }

    private static bool IsSelected(MeshSelection selection, MeshHit hit)
    {
        if (hit.Element == MeshElement.Edge)
        {
            return selection.Edges.Contains(hit.Edge);
        }

        if (hit.Element == MeshElement.Point)
        {
            return selection.Points.Contains(hit.Index);
        }

        return selection.Faces.Contains(hit.Index);
    }

    private static string GetName(MeshDragTool tool)
    {
        if (tool == MeshDragTool.LoopCut)
        {
            return "Loop cut";
        }

        if (tool == MeshDragTool.Weld)
        {
            return "Merge by distance";
        }

        return tool.ToString();
    }

    // A loop cut across the ring through the edge waits for Apply, its cuts, slide and weld set in the Tool tab.
    private void BeginLoopCut(SolidEdge edge)
    {
        MeshMode? mesh = _creator();
        if (mesh is null)
        {
            return;
        }

        MeshDragOptions options = GetOptions();
        if (!mesh.BeginLoopCut(edge, options, (float)Slide))
        {
            _warn("Point at a face with a ring of quads.");
            return;
        }

        _dragSettled = true;
        _report("Loop cut: set its cuts, slide and weld in the Tool tab; Enter applies and Escape cancels.");
        Refresh();
    }

    /// <summary>
    /// Starts a tool whose amount the mouse sets (X, I, C, B): moving it up makes more, a click keeps it, a right-click or Escape
    /// cancels, and a number typed in the tool's box sets it exactly.
    /// </summary>
    public void BeginDrag(MeshDragTool tool)
    {
        if (_creator() is not { } creator)
        {
            return;
        }

        MeshDragOptions options = GetOptions();
        float start = 0;
        if (tool == MeshDragTool.Weld)
        {
            start = (float)Distance;
        }

        if (!creator.BeginMeshDrag(tool, options))
        {
            string what = tool == MeshDragTool.Bevel ? "edges" : "faces";
            if (tool == MeshDragTool.Weld)
            {
                what = "points";
            }

            _warn($"Select {what} first.");
            return;
        }

        _dragFrom = _pointer;
        _dragStart = start;
        _dragSettled = false;
        _arrowDragging = false;
        _heldDrag = false;
        if (tool == MeshDragTool.Bevel)
        {
            // Starting a drag sets the amount to zero, not the previous tool's thickness.
            _dragWrites = true;
            Thickness = start;
            _dragWrites = false;
        }

        if (tool == MeshDragTool.Weld)
        {
            // As Blender's Merge by Distance it is done at once, and its distance and switches are tuned after; the mouse leaves it.
            _dragSettled = true;
            int before = creator.Solid.Points.Count;
            creator.DragMesh(start);
            ReportRemoved(creator, before);
            Refresh();
            return;
        }

        _report($"{tool}: move the mouse up or down and click to set it, then tune it in the Tool tab; Enter applies, Escape cancels.");
        Refresh();
    }

    /// <summary>Keeps what the pending tool shows and puts down the tool taken from the rail, back to Select; false when no tool is pending.</summary>
    public bool ConfirmDrag() => EndDrag(keep: true);

    /// <summary>Whether the pending tool's amount still follows the mouse; a click or a typed number lets go of it.</summary>
    public bool IsFollowing => IsDragging && !_dragSettled;

    /// <summary>
    /// A click in the view while a tool is pending: the first one stops the mouse setting its amount, so its numbers can be tuned in
    /// the Tool tab before Apply (Enter); the tool stays pending either way. False when no tool is pending, so the click selects.
    /// </summary>
    public bool Settle()
    {
        if (!IsDragging)
        {
            return false;
        }

        if (!_dragSettled)
        {
            _dragSettled = true;
            _report($"{ToolName}: tune it in the Tool tab, then Enter or Apply keeps it and Escape cancels.");
            OnPropertyChanged(nameof(IsFollowing));
        }

        return true;
    }

    /// <summary>The confirm bar's Apply (Enter).</summary>
    [RelayCommand]
    public void Apply()
    {
        ConfirmDrag();
    }

    [RelayCommand]
    public void Cancel()
    {
        CancelDrag();
    }

    /// <summary>Puts the mesh back as it was before the dragged tool; false when no tool is dragged.</summary>
    public bool CancelDrag() => EndDrag(keep: false);

    [RelayCommand]
    public void DragExtrude() => BeginDrag(MeshDragTool.Extrude);

    [RelayCommand]
    public void DragInset() => BeginDrag(MeshDragTool.Inset);

    [RelayCommand]
    public void DragBevel() => BeginDrag(MeshDragTool.Bevel);

    /// <summary>Blender's Merge by Distance: joins the selected points that lie within the distance, which the Tool tab tunes before Apply.</summary>
    [RelayCommand]
    public void MergeByDistance()
    {
        BeginDrag(MeshDragTool.Weld);
    }

    /// <summary>Opens Blender's Merge menu at the mouse (M): At Center, Collapse, At First and At Last when points were clicked, By Distance.</summary>
    [RelayCommand]
    public void OpenMergeMenu()
    {
        if (_creator() is null || IsConfirming)
        {
            return;
        }

        IReadOnlyList<MenuChoice> choices = GetMergeMenu();
        MenuRequested?.Invoke(choices);
    }

    /// <summary>Merge's choices, as Blender's: At First and At Last only in the points mode with points clicked in order.</summary>
    public IReadOnlyList<MenuChoice> GetMergeMenu()
    {
        const string Merge = "Merge";
        const string Distance = "Distance";
        List<MenuChoice> choices = new List<MenuChoice>();
        choices.Add(new MenuChoice("At Center", MergeAtCenter, Merge));
        choices.Add(new MenuChoice("Collapse", Collapse, Merge));
        MeshMode? mesh = _creator();
        if (mesh is not null && mesh.MeshSelection.Element == MeshElement.Point)
        {
            if (mesh.MeshSelection.FirstPicked >= 0)
            {
                choices.Add(new MenuChoice("At First", MergeAtFirst, Merge));
            }

            if (mesh.MeshSelection.LastPicked >= 0)
            {
                choices.Add(new MenuChoice("At Last", MergeAtLast, Merge));
            }
        }

        choices.Add(new MenuChoice("By Distance", MergeByDistance, Distance));
        return choices;
    }

    public void MergeAtCenter()
    {
        Merge(MeshMergeKind.AtCenter);
    }

    public void Collapse()
    {
        Merge(MeshMergeKind.Collapse);
    }

    public void MergeAtFirst()
    {
        Merge(MeshMergeKind.AtFirst);
    }

    public void MergeAtLast()
    {
        Merge(MeshMergeKind.AtLast);
    }

    // A merge that acts at once, reported by the points it took away, or why it could not.
    private void Merge(MeshMergeKind kind)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || IsConfirming)
        {
            return;
        }

        int before = mesh.Solid.Points.Count;
        if (mesh.Merge(kind))
        {
            ReportRemoved(mesh, before);
            Refresh();
            return;
        }

        if (kind == MeshMergeKind.Collapse && mesh.MeshSelection.Edges.Count == 0)
        {
            _warn("Select edges to collapse.");
        }
        else if (kind != MeshMergeKind.Collapse && mesh.MeshSelection.Points.Count < 2)
        {
            _warn("Select two points or more to merge.");
        }
        else
        {
            _warn("That merge would leave no closed shape.");
        }
    }

    /// <summary>Opens Blender's Delete menu (X or Delete) at the mouse.</summary>
    public void OpenDeleteMenu()
    {
        if (_creator() is null || IsConfirming)
        {
            return;
        }

        IReadOnlyList<MenuChoice> choices = GetDeleteMenu();
        MenuRequested?.Invoke(choices);
    }

    /// <summary>Delete's choices, as Blender's menu lists them.</summary>
    public IReadOnlyList<MenuChoice> GetDeleteMenu()
    {
        const string Delete = "Delete";
        const string Dissolving = "Dissolve";
        const string Limited = "Limited";
        const string Collapsing = "Collapse";
        List<MenuChoice> choices = new List<MenuChoice>();
        choices.Add(new MenuChoice("Points", DeletePoints, Delete));
        choices.Add(new MenuChoice("Edges", DeleteEdges, Delete));
        choices.Add(new MenuChoice("Faces", DeleteFaces, Delete));
        choices.Add(new MenuChoice("Only Edges & Faces", DeleteOnlyEdgesAndFaces, Delete));
        choices.Add(new MenuChoice("Only Faces", DeleteOnlyFaces, Delete));
        choices.Add(new MenuChoice("Dissolve Points", DissolvePoints, Dissolving));
        choices.Add(new MenuChoice("Dissolve Edges", DissolveEdges, Dissolving));
        choices.Add(new MenuChoice("Dissolve Faces", DissolveFaces, Dissolving));
        choices.Add(new MenuChoice("Limited Dissolve", DissolveLimited, Limited));
        choices.Add(new MenuChoice("Collapse Edges & Faces", Collapse, Collapsing));
        choices.Add(new MenuChoice("Edge Loops", DissolveEdgeLoops, Collapsing));
        return choices;
    }

    public void DeletePoints()
    {
        Delete(MeshDeleteKind.Points);
    }

    public void DeleteEdges()
    {
        Delete(MeshDeleteKind.Edges);
    }

    public void DeleteFaces()
    {
        Delete(MeshDeleteKind.Faces);
    }

    public void DeleteOnlyEdgesAndFaces()
    {
        Delete(MeshDeleteKind.OnlyEdgesAndFaces);
    }

    public void DeleteOnlyFaces()
    {
        Delete(MeshDeleteKind.OnlyFaces);
    }

    public void DissolvePoints()
    {
        Dissolve(MeshDissolveKind.Points);
    }

    public void DissolveEdges()
    {
        Dissolve(MeshDissolveKind.Edges);
    }

    public void DissolveFaces()
    {
        Dissolve(MeshDissolveKind.Faces);
    }

    public void DissolveLimited()
    {
        Dissolve(MeshDissolveKind.Limited);
    }

    public void DissolveEdgeLoops()
    {
        Dissolve(MeshDissolveKind.EdgeLoops);
    }

    /// <summary>Blender's Dissolve Selection (Ctrl+X): the points, edges or faces as the mode picked.</summary>
    public void DissolveByMode()
    {
        MeshElement element = Element;
        if (element == MeshElement.Point)
        {
            Dissolve(MeshDissolveKind.Points);
        }
        else if (element == MeshElement.Edge)
        {
            Dissolve(MeshDissolveKind.Edges);
        }
        else
        {
            Dissolve(MeshDissolveKind.Faces);
        }
    }

    // A dissolve that acts at once, or why it could not.
    private void Dissolve(MeshDissolveKind kind)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || IsConfirming)
        {
            return;
        }

        if (mesh.Dissolve(kind))
        {
            Refresh();
            return;
        }

        if (mesh.MeshSelection.Points.Count == 0)
        {
            _warn("Select something to dissolve.");
        }
        else
        {
            _warn("Nothing there dissolves.");
        }
    }

    /// <summary>Blender's Make Edge/Face (F) on the selection.</summary>
    public void Fill()
    {
        MeshMode? mesh = _creator();
        if (mesh is null || IsConfirming)
        {
            return;
        }

        string problem;
        if (mesh.Fill(out problem))
        {
            Refresh();
            return;
        }

        if (problem.Length > 0)
        {
            _warn(problem);
        }
    }

    /// <summary>Asked by Leave with holes left: names them and offers to fill them and leave, or to keep editing.</summary>
    public void AskToFillHoles(Action? leaveAfterFill = null)
    {
        MeshMode? mesh = _creator();
        if (mesh is null)
        {
            return;
        }

        int holes = mesh.GetHoleCount();
        string count = holes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string rest = " holes; fill them before leaving.";
        if (holes == 1)
        {
            rest = " hole; fill it before leaving.";
        }

        _warn("The shape has " + count + rest);
        List<MenuChoice> choices = new List<MenuChoice>();
        if (holes > 0)
        {
            choices.Add(new MenuChoice("Fill Holes and Leave", FillForThisRequest, "Leave"));
        }

        choices.Add(new MenuChoice("Keep Editing", KeepEditing, "Leave"));
        MenuRequested?.Invoke(choices);

        void FillForThisRequest()
        {
            FillHolesAndLeave(mesh, leaveAfterFill ?? _leave);
        }
    }

    /// <summary>Fills every hole (Blender's Fill Holes) and leaves when the shape is closed.</summary>
    public void FillHolesAndLeave()
    {
        MeshMode? mesh = _creator();
        FillHolesAndLeave(mesh, _leave);
    }

    private void FillHolesAndLeave(MeshMode? mesh, Action leave)
    {
        if (mesh is null || mesh != _creator() || mesh.MeshDrag is not null || mesh.IsTransforming || mesh.Gizmo?.IsDragging == true)
        {
            return;
        }

        mesh.FillHoles();
        Refresh();
        if (!mesh.Solid.IsClosed)
        {
            _warn("A hole whose rim touches itself is left; fill it with F, a step at a time.");
            return;
        }

        leave();
    }

    private void KeepEditing()
    {
    }

    // A delete that acts at once, or why it could not.
    private void Delete(MeshDeleteKind kind)
    {
        MeshMode? mesh = _creator();
        if (mesh is null || IsConfirming)
        {
            return;
        }

        if (mesh.Delete(kind))
        {
            Refresh();
            return;
        }

        if (mesh.MeshSelection.Points.Count == 0)
        {
            _warn("Select something to delete.");
        }
        else
        {
            _warn("That would leave no face; a shape needs one at least.");
        }
    }

    // Blender's report of a merge: how many points it took away.
    private void ReportRemoved(MeshMode mesh, int before)
    {
        int removed = before - mesh.Solid.Points.Count;
        string noun = " points.";
        if (removed == 1)
        {
            noun = " point.";
        }

        string count = removed.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _report("Removed " + count + noun);
    }

    [RelayCommand]
    public void ArmExtrude() => Arm(MeshDragTool.Extrude);

    [RelayCommand]
    public void ArmInset() => Arm(MeshDragTool.Inset);

    [RelayCommand]
    public void ArmBevel() => Arm(MeshDragTool.Bevel);

    [RelayCommand]
    public void ArmLoopCut() => Arm(MeshDragTool.LoopCut);


    /// <summary>The right-click menu of the mesh: the tools, then the switches with what each is set to.</summary>
    public IReadOnlyList<MenuChoice> GetMenu()
    {
        const string Tools = "Tools";
        const string Switches = "Switches";
        if (IsConfirming)
        {
            return
            [
                new MenuChoice("Apply", Apply, Tools, null, "Enter"),
                new MenuChoice("Cancel", Cancel, Tools, null, "Esc"),
            ];
        }

        return
        [
            new MenuChoice("Extrude", DragExtrude, Tools, null, GetGesture(ViewportBindings.Extrude)),
            new MenuChoice("Inset", DragInset, Tools, null, GetGesture(ViewportBindings.Inset)),
            new MenuChoice("Bevel", DragBevel, Tools, null, GetGesture(ViewportBindings.Bevel)),
            new MenuChoice("Loop Cut", LoopCut, Tools, null, GetGesture(ViewportBindings.LoopCut)),
            new MenuChoice("Merge", OpenMergeMenu, Tools, null, GetGesture(ViewportBindings.Weld)),
            new MenuChoice("Make Face", Fill, Tools, null, GetGesture(ViewportBindings.Fill)),
            new MenuChoice("Delete", OpenDeleteMenu, Tools, null, GetGesture(ViewportBindings.Delete)),
            new MenuChoice(Describe("X-ray", SeeThrough), () => SeeThrough = !SeeThrough, Switches, null, GetGesture(ViewportBindings.SeeThrough)),
            new MenuChoice(Describe("Mirror", Mirror), () => Mirror = !Mirror, Switches),
            new MenuChoice(Describe("Round Bevels", Round), () => Round = !Round, Switches),
        ];
    }

    // The bound keys of the bindings, as "E, I, Ctrl+B and M"; empty when none has one.
    private string JoinKeys(string first, string second, string third, string fourth, string fifth)
    {
        List<string> keys = new List<string>();
        AddKey(keys, first);
        AddKey(keys, second);
        AddKey(keys, third);
        AddKey(keys, fourth);
        AddKey(keys, fifth);
        if (keys.Count == 0)
        {
            return string.Empty;
        }

        if (keys.Count == 1)
        {
            return keys[0];
        }

        System.Text.StringBuilder text = new System.Text.StringBuilder();
        for (int index = 0; index < keys.Count - 1; index++)
        {
            if (index > 0)
            {
                text.Append(", ");
            }

            text.Append(keys[index]);
        }

        text.Append(" and ");
        text.Append(keys[keys.Count - 1]);
        return text.ToString();
    }

    private void AddKey(List<string> keys, string id)
    {
        string? key = GetGesture(id);
        if (key is not null)
        {
            keys.Add(key);
        }
    }

    /// <summary>The key of a binding as the menu shows it, or null for none.</summary>
    private string? GetGesture(string id)
    {
        KeyBinding? binding = _bindings.Get(id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
    }

    partial void OnAmountChanged(double value) => TypeDragAmount(value, MeshDragTool.Extrude);

    partial void OnThicknessChanged(double value)
    {
        TypeDragAmount(value, MeshDragTool.Inset);
        TypeDragAmount(value, MeshDragTool.Bevel);
        OnPropertyChanged(nameof(Profile));
    }

    partial void OnDistanceChanged(double value)
    {
        TypeDragAmount(value, MeshDragTool.Weld);
        ReportMergeByDistance();
    }

    partial void OnMergeUnselectedChanged(bool value)
    {
        RefreshDragOptions();
        ReportMergeByDistance();
    }

    partial void OnMergeCentroidChanged(bool value)
    {
        RefreshDragOptions();
    }

    // A pending Merge by Distance tells how many points it takes away after each change, as Blender's does.
    private void ReportMergeByDistance()
    {
        MeshMode? mesh = _creator();
        if (mesh is null || mesh.MeshDrag != MeshDragTool.Weld)
        {
            return;
        }

        ReportRemoved(mesh, mesh.DragStartPoints);
    }

    partial void OnSlideChanged(double value) => TypeDragAmount(value, MeshDragTool.LoopCut);

    partial void OnCutsChanged(double value)
    {
        MeshMode? mesh = _creator();
        if (mesh is not null)
        {
            mesh.PreviewCuts = (int)value;
        }

        RefreshDragOptions();
    }

    partial void OnWeldDistanceChanged(double value) => RefreshDragOptions();

    partial void OnRoundChanged(bool value) => RefreshDragOptions();

    // Rows and roundness reach a pending bevel at once.
    private void RefreshDragOptions()
    {
        MeshDragOptions options = GetOptions();
        _creator()?.SetMeshDragOptions(options);
        RefreshAmount();
    }

    private MeshDragOptions GetOptions()
    {
        return new MeshDragOptions((int)Rows, Round, (int)Cuts, (float)WeldDistance, MergeUnselected, MergeCentroid);
    }

    private static string Describe(string name, bool on) => on ? $"{name}: On" : $"{name}: Off";

    private static bool UsesThickness(MeshDragTool tool) => tool is MeshDragTool.Inset or MeshDragTool.Bevel;

    // A number typed while its tool is dragged sets the amount, and the mouse lets go of it.
    private void TypeDragAmount(double value, MeshDragTool typed)
    {
        if (_dragWrites || _creator() is not { MeshDrag: { } tool } creator || tool != typed)
        {
            return;
        }

        _dragSettled = true;
        creator.DragMesh((float)value);
        RefreshAmount();
    }

    private bool EndDrag(bool keep)
    {
        if (_creator() is not { MeshDrag: not null } creator)
        {
            return false;
        }

        creator.EndMeshDrag(keep);
        if (keep)
        {
            creator.Armed = null;
        }

        _arrowDragging = false;
        _report(keep ? "Kept." : "Cancelled.");
        Refresh();
        return true;
    }

    /// <summary>Turns the mirror on or off (M).</summary>
    [RelayCommand]
    public void ToggleSeeThrough()
    {
        SeeThrough = !SeeThrough;
    }

    [RelayCommand]
    public void ToggleMirror()
    {
        Mirror = !Mirror;
    }

    /// <summary>Leaves the solid for the editor under it (Leave, Tab).</summary>
    [RelayCommand]
    public void Leave() => _leave();

    [RelayCommand]
    public void Extrude() => Run(creator => creator.ExtrudeMesh((float)Amount), "Select faces to extrude.");

    [RelayCommand]
    public void Inset() => Run(creator => creator.InsetMesh((float)Thickness), "Select faces to inset.");

    [RelayCommand]
    public void Bevel() => Run(creator => creator.BevelMesh((float)Thickness, (int)Rows, Round), "Select edges to bevel, or one can't take it.");

    /// <summary>Starts a loop cut across the ring of the face under the mouse (L), waiting for Apply.</summary>
    [RelayCommand]
    public void LoopCut()
    {
        MeshMode? mesh = _creator();
        if (mesh is null)
        {
            return;
        }

        MeshHit? hit = mesh.PickFace(_pointer, _size.Width, _size.Height);
        if (hit is null)
        {
            _warn("Point at a face with a ring of quads.");
            return;
        }

        BeginLoopCut(hit.Value.Edge);
    }

    [RelayCommand]
    public void ApplyTransform() => Run(creator => _transform.Apply(creator), "Select points, edges or faces first.");

    private void SetElement(bool on, MeshElement element)
    {
        if (on)
        {
            Element = element;
            Refresh();
        }
    }

    private void Run(Func<MeshMode, bool> tool, string failure)
    {
        if (_creator() is not { } creator)
        {
            return;
        }

        if (!tool(creator))
        {
            _warn(failure);
        }

        NotifyTransform();
    }

    private void SetTransform(Vector3 values)
    {
        _transform.Values = values;
        NotifyTransform();
    }

    private void NotifyTransform()
    {
        OnPropertyChanged(nameof(TransformX));
        OnPropertyChanged(nameof(TransformY));
        OnPropertyChanged(nameof(TransformZ));
        OnPropertyChanged(nameof(TransformTool));
        OnPropertyChanged(nameof(TransformToolIndex));
    }
}
