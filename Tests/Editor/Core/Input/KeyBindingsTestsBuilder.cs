using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Tests.Input;

/// <summary>The viewport's and the mesh's bindings, as the editor's list of tools adds them.</summary>
internal static class KeyBindingsTestsBuilder
{
    public static KeyBindings Build()
    {
        KeyBindings bindings = new KeyBindings();
        ViewportBindings.Register(bindings);
        return bindings;
    }
}
