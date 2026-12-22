using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Debug;

/// <summary>The push constants of DebugView.hlsl: the frame's buffer, the <see cref="DebugView"/> to draw and render pixels to an output pixel.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DebugViewConstants
{
    public uint Frame;
    public uint View;
    public Vector2 Scale;

    public DebugViewConstants(uint frame, DebugView view, Vector2 scale)
    {
        Frame = frame;
        View = (uint)view;
        Scale = scale;
    }
}
