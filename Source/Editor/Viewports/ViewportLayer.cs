using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

/// <summary>An editor hidden under the one opened over it, with the view it had when a creator covered it, given back as that closes.</summary>
internal sealed class ViewportLayer
{
    public ViewportLayer(IViewportMode mode, bool covered)
    {
        Mode = mode;
        IsCovered = covered;
    }

    /// <summary>The editor hidden.</summary>
    public IViewportMode Mode { get; }

    /// <summary>Whether a creator covers it with a stage of its own, so its view is kept and given back.</summary>
    public bool IsCovered { get; }

    public ViewportModeType ModeType { get; set; }

    public Entity? Selected { get; set; }

    public string? KeptInColour { get; set; }

    public string? SeeThrough { get; set; }

    public Vector3 Pivot { get; set; }

    public float Yaw { get; set; }

    public float Pitch { get; set; }

    public float Distance { get; set; }

    public CameraProjection Projection { get; set; }
}
