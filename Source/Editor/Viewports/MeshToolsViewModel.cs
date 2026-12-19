using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Menus;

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
            return amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";
        }
    }

    /// <summary>Where the amount label stands, in the viewport's own units, just right of and above the mouse.</summary>
    public double CursorLeft { get; private set; }

    /// <summary>The top of the amount label, in the viewport's own units.</summary>
    public double CursorTop { get; private set; }

    /// <summary>Places the amount label beside the mouse for the frame; the mouse is in pixels, the label in the view's units.</summary>
    public void Place(double scaling)
    {
        if (!IsDragging)
        {
            return;
        }

        double safe = Math.Max(scaling, 0.01);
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

    [ObservableProperty]
    public partial double Amount { get; set; } = 0.25;

    [ObservableProperty]
    public partial double Thickness { get; set; } = 0.1;

    [ObservableProperty]
    public partial double Rows { get; set; } = 1;

    [ObservableProperty]
    public partial double Cuts { get; set; } = 1;

    [ObservableProperty]
    public partial double Slide { get; set; }

    [ObservableProperty]
    public partial bool Round { get; set; }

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

    /// <summary>The tool whose amount is following the mouse, or null.</summary>
    public MeshDragTool? ActiveTool => _creator()?.MeshDrag;

    /// <summary>Whether the Tool tab has something to show: the mesh is entered.</summary>
    public bool HasToolOptions => IsMeshMode;

    /// <summary>The Tool tab's heading: the tool in hand, or what the gizmo does when none is.</summary>
    public string ToolName
    {
        get
        {
            return ActiveTool?.ToString() ?? "Selection";
        }
    }

    public bool ShowsAmount => ActiveTool == MeshDragTool.Extrude;

    public bool ShowsThickness => ActiveTool is MeshDragTool.Inset or MeshDragTool.Bevel;

    public bool ShowsBevel => ActiveTool == MeshDragTool.Bevel;

    /// <summary>What the thickness is called for the held tool: a hollow's wall, else a width.</summary>
    public string ThicknessName => "Width";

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
        if (_dragSettled || _creator() is not { MeshDrag: { } tool } creator)
        {
            return;
        }

        float amount = creator.GetMeshDragAmount(_dragFrom, pixel, height);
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
        else
        {
            Amount = shown;
        }

        _dragWrites = false;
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

        MeshDragOptions options = new((int)Rows, Round);
        if (!creator.BeginMeshDrag(tool, options))
        {
            string what = tool == MeshDragTool.Bevel ? "edges" : "faces";
            _warn($"Select {what} first.");
            return;
        }

        _dragFrom = _pointer;
        _dragSettled = false;
        _report($"{tool}: move the mouse up or down and click to set it, then tune it in the Tool tab; Enter applies, Escape cancels.");
        Refresh();
    }

    /// <summary>Keeps what the pending tool shows; false when no tool is pending.</summary>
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

    /// <summary>The right-click menu of the mesh: the tools, then the switches with what each is set to.</summary>
    public IReadOnlyList<MenuChoice> GetMenu()
    {
        const string Tools = "Tools";
        const string Switches = "Switches";
        return
        [
            new MenuChoice("Extrude", DragExtrude, Tools, null, GetGesture(ViewportBindings.Extrude)),
            new MenuChoice("Inset", DragInset, Tools, null, GetGesture(ViewportBindings.Inset)),
            new MenuChoice("Bevel", DragBevel, Tools, null, GetGesture(ViewportBindings.Bevel)),
            new MenuChoice("Loop Cut", LoopCut, Tools, null, GetGesture(ViewportBindings.LoopCut)),
            new MenuChoice(Describe("Mirror", Mirror), () => Mirror = !Mirror, Switches),
            new MenuChoice(Describe("Round Bevels", Round), () => Round = !Round, Switches),
        ];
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

    partial void OnAmountChanged(double value) => TypeDragAmount(value, thickness: false);

    partial void OnThicknessChanged(double value) => TypeDragAmount(value, thickness: true);

    partial void OnRowsChanged(double value) => RefreshDragOptions();

    partial void OnRoundChanged(bool value) => RefreshDragOptions();

    // Rows and roundness reach a pending bevel at once.
    private void RefreshDragOptions()
    {
        MeshDragOptions options = new((int)Rows, Round);
        _creator()?.SetMeshDragOptions(options);
    }

    private static string Describe(string name, bool on) => on ? $"{name}: On" : $"{name}: Off";

    private static bool UsesThickness(MeshDragTool tool) => tool is MeshDragTool.Inset or MeshDragTool.Bevel;

    // A number typed while its tool is dragged sets the amount, and the mouse lets go of it.
    private void TypeDragAmount(double value, bool thickness)
    {
        if (_dragWrites || _creator() is not { MeshDrag: { } tool } creator || UsesThickness(tool) != thickness)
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
        _report(keep ? "Kept." : "Cancelled.");
        Refresh();
        return true;
    }

    /// <summary>Turns the mirror on or off (M).</summary>
    [RelayCommand]
    public void ToggleMirror()
    {
        Mirror = !Mirror;
    }

    /// <summary>Leaves the solid for the scene (Done, Escape).</summary>
    [RelayCommand]
    public void Leave() => _leave();

    [RelayCommand]
    public void Extrude() => Run(creator => creator.ExtrudeMesh((float)Amount), "Select faces to extrude.");

    [RelayCommand]
    public void Inset() => Run(creator => creator.InsetMesh((float)Thickness), "Select faces to inset.");

    [RelayCommand]
    public void Bevel() => Run(creator => creator.BevelMesh((float)Thickness, (int)Rows, Round), "Select edges to bevel, or one can't take it.");

    [RelayCommand]
    public void LoopCut() => Run(creator => creator.LoopCutMesh(_pointer, _size.Width, _size.Height, (int)Cuts, (float)Slide), "Point at a face with a ring of quads.");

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
