using Straylight.Editor.Core.Cameras;

namespace Straylight.Editor.Core.Input;

/// <summary>
/// The viewport's own bindings and those of an entered mesh, with the keys of the old editor. Escape (leave, cancel) and Enter
/// (apply) stay fixed, and so do the camera's keys while the right button is held.
/// </summary>
public static class ViewportBindings
{
    public const string Viewport = "Viewport";
    public const string Mesh = "Mesh";

    public const string Select = "Viewport.Select";
    public const string Move = "Viewport.Move";
    public const string Rotate = "Viewport.Rotate";
    public const string Scale = "Viewport.Scale";
    public const string GameView = "Viewport.GameView";
    public const string Delete = "Viewport.Delete";
    public const string Frame = "Viewport.Frame";
    public const string SwitchMode = "Viewport.SwitchMode";

    public const string Points = "Mesh.Points";
    public const string Edges = "Mesh.Edges";
    public const string Faces = "Mesh.Faces";
    public const string Extrude = "Mesh.Extrude";
    public const string Inset = "Mesh.Inset";
    public const string Bevel = "Mesh.Bevel";
    public const string LoopCut = "Mesh.LoopCut";
    public const string Mirror = "Mesh.Mirror";
    public const string Weld = "Mesh.Weld";
    public const string SeeThrough = "Mesh.SeeThrough";

    public static void Register(KeyBindings bindings)
    {
        bindings.Add(Viewport, "Select", "Select", new KeyChord(ViewportKey.Q));
        bindings.Add(Viewport, "Move", "Move", new KeyChord(ViewportKey.W));
        bindings.Add(Viewport, "Rotate", "Rotate", new KeyChord(ViewportKey.E));
        bindings.Add(Viewport, "Scale", "Scale", new KeyChord(ViewportKey.R));
        bindings.Add(Viewport, "GameView", "Game view", new KeyChord(ViewportKey.G));
        bindings.Add(Viewport, "Delete", "Delete", new KeyChord(ViewportKey.Delete));
        bindings.Add(Viewport, "Frame", "Frame selected", new KeyChord(ViewportKey.F));
        bindings.Add(Viewport, "SwitchMode", "Composition or Greybox", new KeyChord(ViewportKey.Tab));
        bindings.Add(Mesh, "Points", "Points", new KeyChord(ViewportKey.One));
        bindings.Add(Mesh, "Edges", "Edges", new KeyChord(ViewportKey.Two));
        bindings.Add(Mesh, "Faces", "Faces", new KeyChord(ViewportKey.Three));
        bindings.Add(Mesh, "Extrude", "Extrude", new KeyChord(ViewportKey.X));
        bindings.Add(Mesh, "Inset", "Inset", new KeyChord(ViewportKey.I));
        bindings.Add(Mesh, "Bevel", "Bevel", new KeyChord(ViewportKey.B));
        bindings.Add(Mesh, "LoopCut", "Loop cut", new KeyChord(ViewportKey.L));
        bindings.Add(Mesh, "Mirror", "Mirror", new KeyChord(ViewportKey.M));
        bindings.Add(Mesh, "Weld", "Weld", new KeyChord(ViewportKey.J));
        bindings.Add(Mesh, "SeeThrough", "X-ray", new KeyChord(ViewportKey.Z));
    }
}
