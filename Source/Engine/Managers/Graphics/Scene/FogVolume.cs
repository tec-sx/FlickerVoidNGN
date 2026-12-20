using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// A pocket of fog: mist over a pond, smoke in a room, damp in a cellar. Its density adds to the mood's in the lit fog, so the sun,
/// lamps and probes light it as they light the rest of the air.
/// </summary>
public struct FogVolume
{
    public FogShape Shape;

    /// <summary>Width, height and length of the box the fog fills, centred on the volume's place.</summary>
    public Vector3 Size;

    /// <summary>How much of the light crossing a world unit of it the fog absorbs or scatters, at its densest.</summary>
    public float Density;

    /// <summary>The colour the fog scatters light with, as the mood's fog colour does.</summary>
    public Vector3 Color;

    /// <summary>The share of each half size, from the edge inward, over which the fog thins to nothing at the edge.</summary>
    public float EdgeSoftness;

    /// <summary>How fast the fog thins upward from the bottom of its box: by e every 1 / falloff units; 0 keeps it even.</summary>
    public float HeightFalloff;

    /// <summary>How far the fog's own drifting noise breaks it up: 0 keeps it smooth, 1 tears it into wisps.</summary>
    public float Noise;

    /// <summary>The size of the noise's blobs, in world units.</summary>
    public float NoiseScale;

    /// <summary>How fast the noise drifts the way the mood's fog wind blows, in world units a second.</summary>
    public float WindSpeed;

    /// <summary>A white box of fog 4 by 3 by 4 units, of density 0.2, thinning over its outer 30 percent, its noise 4 units across drifting at 0.4.</summary>
    public static FogVolume Default()
    {
        FogVolume volume = new FogVolume();
        volume.Shape = FogShape.Box;
        volume.Size = new Vector3(4, 3, 4);
        volume.Density = 0.2f;
        volume.Color = Vector3.One;
        volume.EdgeSoftness = 0.3f;
        volume.NoiseScale = 4;
        volume.WindSpeed = 0.4f;
        return volume;
    }
}
