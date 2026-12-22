using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Rendering.Sky;

/// <summary>
/// The push constants of Weather.hlsl: the frame's buffer, which particles (rain or dust) and how many, the time they move by, the
/// box they fill, how bright they are, a streak's length, their velocity and their width in render pixels.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WeatherConstants
{
    public uint Frame;
    public uint Kind;
    public uint Count;
    public float Time;
    public Vector3 Center;
    public float Brightness;
    public Vector3 Size;
    public float Length;
    public Vector3 Velocity;
    public float Width;
}
