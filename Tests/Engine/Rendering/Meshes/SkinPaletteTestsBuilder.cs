using FlickerVoid.Engine.Rendering.Meshes;

namespace FlickerVoid.Engine.Rendering.Tests.Meshes;

/// <summary>Makes the palette under test, before its first frame.</summary>
public sealed class SkinPaletteTestsBuilder
{
    public SkinPalette Build() => new();
}
