namespace Straylight.Editor.Game;

/// <summary>A part of the picture the editor's view can leave out, while the game's own views keep it.</summary>
public enum ViewSwitchType
{
    Sky,
    LocalLights,
    Probes,
    LiveProbes,
    RayTracing,
    DepthFades,
    Count,
}
