using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Viewports;

/// <summary>The keys that size and strengthen the brush, the same in every mode that has one.</summary>
public static class BrushKeys
{
    public const string Section = "Brush";

    public const string Smaller = Section + ".Smaller";
    public const string Larger = Section + ".Larger";
    public const string DragSize = Section + ".DragSize";
    public const string DragStrength = Section + ".DragStrength";

    public static void Register(KeyBindings bindings)
    {
        bindings.Add(Section, "Smaller", "Brush smaller", new KeyChord(ViewportKey.BracketLeft));
        bindings.Add(Section, "Larger", "Brush larger", new KeyChord(ViewportKey.BracketRight));
        bindings.Add(Section, "DragSize", "Drag the brush's size", new KeyChord(ViewportKey.F));
        bindings.Add(Section, "DragStrength", "Drag the brush's strength", new KeyChord(ViewportKey.F, ChordModifiers.Shift));
    }
}
