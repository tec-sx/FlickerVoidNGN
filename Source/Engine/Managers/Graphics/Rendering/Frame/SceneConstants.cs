using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Graphics.Rendering.Lights;

namespace Straylight.Engine.Managers.Graphics.Rendering.Frame;

/// <summary>The push constants of SceneSurface.hlsl: the frame buffer, the draw's number, and for copies their buffer and the list of those in view.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct SceneConstants
{
    public uint Frame;
    public uint Draw;
    public uint Copies;
    public uint Visible;

    public SceneConstants(uint frame, uint draw)
    {
        Frame = frame;
        Draw = draw;
        Copies = GpuLight.None;
        Visible = GpuLight.None;
    }
}
