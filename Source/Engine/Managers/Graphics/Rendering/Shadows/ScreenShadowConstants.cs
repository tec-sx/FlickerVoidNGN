using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Shadows;

/// <summary>The push constants of ScreenShadows.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct ScreenShadowConstants
{
    public uint Frame;
    public uint Output;

    public ScreenShadowConstants(uint frame, uint output)
    {
        Frame = frame;
        Output = output;
    }
}
