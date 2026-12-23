using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Scene;

/// <summary>The numbers of a kind of water, as Water.hlsl reads them, 112 bytes; colours linear, lengths in metres.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct WaterLookValues
{
    /// <summary>How fast the water takes each colour of the light that crosses it, a metre.</summary>
    public Vector3 Absorption;

    /// <summary>How fast the water's own colour takes over what is seen through it, a metre.</summary>
    public float Murk;

    /// <summary>The water's own colour, where it is deep.</summary>
    public Vector3 Scatter;

    /// <summary>How much light comes through thin crests toward the sun.</summary>
    public float Peak;

    public Vector3 FoamColor;

    /// <summary>How tight its highlights are, from 0 to 1.</summary>
    public float Gloss;

    /// <summary>The scale of its mirror.</summary>
    public float Reflection;

    /// <summary>How far the bed is bent, at a metre of depth.</summary>
    public float Refraction;

    /// <summary>How much of the surface one tile of the small ripples covers, and how much they tilt it.</summary>
    public float DetailScale;
    public float DetailStrength;

    /// <summary>How much paint clear shallow water is; the canvas shows through less than 1.</summary>
    public float Paint;

    /// <summary>Foam on folding crests, and the depth under which shores and what stands in the water foam.</summary>
    public float FoamCrest;
    public float FoamShore;

    /// <summary>The scale of the foam the map and the simulation carry, how much one tile of its painting covers, and how many seconds it lasts.</summary>
    public float FoamFlow;
    public float FoamScale;
    public float FoamLife;

    /// <summary>How strong the light's net on the bed is, and the depth at which it has faded.</summary>
    public float Caustics;
    public float CausticDepth;

    /// <summary>How far above the level the bank is wet.</summary>
    public float WetHeight;

    /// <summary>The light shafts seen from under the surface.</summary>
    public float Shafts;

    /// <summary>The depth from which waves stand whole; they fall to nothing at the waterline.</summary>
    public float DampDepth;

    /// <summary>The height of a ribbon's ripple at a metre a second.</summary>
    public float Ripple;
}
