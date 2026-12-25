using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Input;

/// <summary>
/// The viewport's own bindings and those of an entered mesh, with Blender's keys: G, R and S move, rotate and scale with the mouse,
/// A selects all, H hides, X deletes, Tab steps through Greybox and editing, E extrudes. Escape and Enter stay fixed,
/// and so do the camera's keys while the right button is held.
/// </summary>
public static class ViewportBindings
{
    public const string Viewport = "Viewport";
    public const string Mesh = "Mesh";

    public const string Select = "Viewport.Select";
    public const string Move = "Viewport.Move";
    public const string Rotate = "Viewport.Rotate";
    public const string Scale = "Viewport.Scale";
    public const string Grab = "Viewport.Grab";
    public const string Turn = "Viewport.Turn";
    public const string Resize = "Viewport.Resize";
    public const string Edit = "Viewport.Edit";
    public const string SwitchMode = "Viewport.SwitchMode";
    public const string SwitchModeBack = "Viewport.SwitchModeBack";
    public const string SelectAll = "Viewport.SelectAll";
    public const string SelectNone = "Viewport.SelectNone";
    public const string InvertSelection = "Viewport.InvertSelection";
    public const string Hide = "Viewport.Hide";
    public const string HideUnselected = "Viewport.HideUnselected";
    public const string Reveal = "Viewport.Reveal";
    public const string Delete = "Viewport.Delete";
    public const string DeleteSecond = "Viewport.DeleteSecond";
    public const string Duplicate = "Viewport.Duplicate";
    public const string Frame = "Viewport.Frame";
    public const string FrameAll = "Viewport.FrameAll";
    public const string GameView = "Viewport.GameView";
    public const string Notice = "Viewport.Notice";

    public const string Points = "Mesh.Points";
    public const string Edges = "Mesh.Edges";
    public const string Faces = "Mesh.Faces";
    public const string Extrude = "Mesh.Extrude";
    public const string Inset = "Mesh.Inset";
    public const string Bevel = "Mesh.Bevel";
    public const string LoopCut = "Mesh.LoopCut";
    public const string Mirror = "Mesh.Mirror";
    public const string Weld = "Mesh.Weld";
    public const string Fill = "Mesh.Fill";
    public const string Dissolve = "Mesh.Dissolve";
    public const string SelectLinked = "Mesh.SelectLinked";
    public const string DeselectLinked = "Mesh.DeselectLinked";
    public const string SelectLinkedAll = "Mesh.SelectLinkedAll";
    public const string SeeThrough = "Mesh.SeeThrough";

    public static void Register(KeyBindings bindings)
    {
        bindings.Add(Viewport, "Grab", "Move", new KeyChord(ViewportKey.G));
        bindings.Add(Viewport, "Turn", "Rotate", new KeyChord(ViewportKey.R));
        bindings.Add(Viewport, "Resize", "Scale", new KeyChord(ViewportKey.S));
        bindings.Add(Viewport, "Select", "Select tool", KeyChord.None);
        bindings.Add(Viewport, "Move", "Move tool", KeyChord.None);
        bindings.Add(Viewport, "Rotate", "Rotate tool", KeyChord.None);
        bindings.Add(Viewport, "Scale", "Scale tool", KeyChord.None);
        bindings.Add(Viewport, "Edit", "Step through Greybox and editing", new KeyChord(ViewportKey.Tab));
        bindings.Add(Viewport, "SwitchMode", "Next mode: Composition, Greybox, Landscape, Paint", new KeyChord(ViewportKey.Tab, ChordModifiers.Ctrl));
        bindings.Add(Viewport, "SwitchModeBack", "Mode before", new KeyChord(ViewportKey.Tab, ChordModifiers.Ctrl | ChordModifiers.Shift));
        bindings.Add(Viewport, "SelectAll", "Select all", new KeyChord(ViewportKey.A));
        bindings.Add(Viewport, "SelectNone", "Select none", new KeyChord(ViewportKey.A, ChordModifiers.Alt));
        bindings.Add(Viewport, "InvertSelection", "Invert selection", new KeyChord(ViewportKey.I, ChordModifiers.Ctrl));
        bindings.Add(Viewport, "Hide", "Hide selected", new KeyChord(ViewportKey.H));
        bindings.Add(Viewport, "HideUnselected", "Hide unselected", new KeyChord(ViewportKey.H, ChordModifiers.Shift));
        bindings.Add(Viewport, "Reveal", "Show hidden", new KeyChord(ViewportKey.H, ChordModifiers.Alt));
        bindings.Add(Viewport, "Delete", "Delete", new KeyChord(ViewportKey.X));
        bindings.Add(Viewport, "DeleteSecond", "Delete, second key", new KeyChord(ViewportKey.Delete));
        bindings.Add(Viewport, "Duplicate", "Duplicate", new KeyChord(ViewportKey.D, ChordModifiers.Shift));
        bindings.Add(Viewport, "Frame", "Frame selected", new KeyChord(ViewportKey.NumPadPeriod));
        bindings.Add(Viewport, "FrameAll", "Frame all", new KeyChord(ViewportKey.Home));
        bindings.Add(Viewport, "GameView", "Game view", new KeyChord(ViewportKey.NumPadZero));
        bindings.Add(Viewport, "Notice", "What do they notice?", new KeyChord(ViewportKey.N));
        bindings.Add(Mesh, "Points", "Points", new KeyChord(ViewportKey.One));
        bindings.Add(Mesh, "Edges", "Edges", new KeyChord(ViewportKey.Two));
        bindings.Add(Mesh, "Faces", "Faces", new KeyChord(ViewportKey.Three));
        bindings.Add(Mesh, "Extrude", "Extrude", new KeyChord(ViewportKey.E));
        bindings.Add(Mesh, "Inset", "Inset", new KeyChord(ViewportKey.I));
        bindings.Add(Mesh, "Bevel", "Bevel", new KeyChord(ViewportKey.B, ChordModifiers.Ctrl));
        bindings.Add(Mesh, "LoopCut", "Loop cut", new KeyChord(ViewportKey.R, ChordModifiers.Ctrl));
        bindings.Add(Mesh, "Mirror", "Mirror", KeyChord.None);
        bindings.Add(Mesh, "Weld", "Merge", new KeyChord(ViewportKey.M));
        bindings.Add(Mesh, "Fill", "Make face", new KeyChord(ViewportKey.F));
        bindings.Add(Mesh, "Dissolve", "Dissolve", new KeyChord(ViewportKey.X, ChordModifiers.Ctrl));
        bindings.Add(Mesh, "SelectLinked", "Select linked", new KeyChord(ViewportKey.L));
        bindings.Add(Mesh, "DeselectLinked", "Deselect linked", new KeyChord(ViewportKey.L, ChordModifiers.Shift));
        bindings.Add(Mesh, "SelectLinkedAll", "Select linked to selection", new KeyChord(ViewportKey.L, ChordModifiers.Ctrl));
        bindings.Add(Mesh, "SeeThrough", "X-ray", new KeyChord(ViewportKey.Z, ChordModifiers.Alt));
    }

    /// <summary>Whether the key deletes, by either of Delete's keys.</summary>
    public static bool IsDelete(KeyBindings bindings, ViewportKey key, ChordModifiers modifiers)
    {
        return bindings.Is(Delete, key, modifiers) || bindings.Is(DeleteSecond, key, modifiers);
    }
}
