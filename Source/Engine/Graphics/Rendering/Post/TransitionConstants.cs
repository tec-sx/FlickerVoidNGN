using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Post;

/// <summary>The push constants of Transition.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct TransitionConstants
{
    public Vector3 FadeColor;
    public float Fade;
    public uint Held;
    public float Dissolve;
    public uint LinearOutput;
}
