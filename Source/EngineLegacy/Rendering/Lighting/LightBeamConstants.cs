using System.Numerics;
using System.Runtime.InteropServices;

namespace FlickerVoid.EngineLegacy.Rendering.Lighting;

/// <summary>
/// The push constants of Shaders/LightBeams.hlsl: the beams' light as a share of the sun's, how high above the base the lit air
/// reaches, the base's height, the frame's buffer, the half size texture the lit air is marched into and the HDR target.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct LightBeamConstants(Vector3 Color, float Height, float Base, uint Frame, uint Shafts, uint Output);
