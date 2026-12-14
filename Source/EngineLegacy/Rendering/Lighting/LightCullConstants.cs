using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>
/// The push constants of Shaders/LightCull.hlsl: the frame buffer holding the lights, the cluster buffer written, the camera's
/// slicing and extents, and the view matrix's columns, which turn a light into view space.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct LightCullConstants(
    uint Frame,
    uint Output,
    uint LightCount,
    uint Logarithmic,
    float Near,
    float Far,
    Vector2 Extent,
    Vector4 ViewX,
    Vector4 ViewY,
    Vector4 ViewZ);
