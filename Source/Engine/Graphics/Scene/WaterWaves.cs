using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>
/// The eight waves of a water surface, one field after another and a lane a wave, 256 bytes, so the shaders (Waves.hlsl) and whoever
/// asks for the surface on the processor work all eight out at once from the same numbers. On a ribbon the waves run along its course,
/// their amplitudes shares of the ribbon's ripple. Time turns round after <see cref="Period"/>, which every frequency divides, so a
/// float holds it exactly enough however long the game runs.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct WaterWaves
{
    public const int Count = 8;

    /// <summary>The seconds after which every wave stands where it stood.</summary>
    public const double Period = 4096;

    /// <summary>The way each runs, a unit on x and z.</summary>
    public Vector256<float> DirectionX;
    public Vector256<float> DirectionZ;

    /// <summary>How many radians each turns a metre, and a second.</summary>
    public Vector256<float> Number;
    public Vector256<float> Frequency;

    /// <summary>How high its crests stand over the level, in metres.</summary>
    public Vector256<float> Amplitude;

    /// <summary>How far it draws the water together at its crests, as a share of its amplitude.</summary>
    public Vector256<float> Steepness;

    /// <summary>Where in its turn each stands at time 0, in radians.</summary>
    public Vector256<float> Phase;

    /// <summary>1 moves the surface, 0 only tilts it: a wave too short for the mesh.</summary>
    public Vector256<float> Geometric;
}
