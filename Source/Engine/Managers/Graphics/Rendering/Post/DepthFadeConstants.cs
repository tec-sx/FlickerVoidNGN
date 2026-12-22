using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Post;

/// <summary>The push constants of DepthFade.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct DepthFadeConstants
{
    public Grading Grade;
    public uint Frame;
    public uint Output;

    public DepthFadeConstants(in Grading grade, uint frame, uint output)
    {
        Grade = grade;
        Frame = frame;
        Output = output;
    }
}
