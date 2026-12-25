namespace Straylight.Editor.Core.Overlays;

/// <summary>The viewport icons for entities without a mesh of their own; each is Icons/&lt;name&gt;.png, from Material Symbols (Decal from Lucide, Diamond drawn here).</summary>
public enum EditorIcon
{
    PointLight,
    SpotLight,
    Camera,
    IrradianceVolume,
    CameraCue,
    Fog,
    Indoor,
    Trigger,

    /// <summary>A decal that hangs on nothing, so that it may lie on nothing too.</summary>
    Decal,

    /// <summary>A volume that nothing reads yet: a shape waiting for its meaning.</summary>
    Volume,

    /// <summary>An entity the game draws nothing for and no other icon shows, so it can be found and picked.</summary>
    Diamond,
}
