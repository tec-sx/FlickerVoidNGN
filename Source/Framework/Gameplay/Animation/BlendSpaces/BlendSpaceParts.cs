using System;

using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>What <see cref="BlendSpaceBuilder"/> makes a <see cref="BlendSpace"/> of.</summary>
internal sealed class BlendSpaceParts
{
    public BlendSpaceAxis[] Axes = Array.Empty<BlendSpaceAxis>();

    /// <summary>The clips, each once for each rate it plays at.</summary>
    public Clip[] Clips = Array.Empty<Clip>();

    public float[] ClipRates = Array.Empty<float>();

    /// <summary>Each clip's phase markers in its seconds, rising, the last its first a length on; null where it has none.</summary>
    public float[]?[] Markers = Array.Empty<float[]?>();

    public int[] ExampleClips = Array.Empty<int>();

    public float[] Positions = Array.Empty<float>();

    public int[] Faces = Array.Empty<int>();

    /// <summary>Each axis's range: its lowest value and how far it reaches.</summary>
    public float[] Minimum = Array.Empty<float>();

    public float[] Extent = Array.Empty<float>();

    /// <summary>The examples' lowest and highest places on each axis.</summary>
    public float[] ExampleMinimum = Array.Empty<float>();

    public float[] ExampleMaximum = Array.Empty<float>();

    /// <summary>Each axis's grid lines, from 0 at the range's lowest to 1 at its highest.</summary>
    public float[][] Lines = Array.Empty<float[]>();

    public int[] GridExamples = Array.Empty<int>();

    public float[] GridWeights = Array.Empty<float>();

    public BlendSpaceSync Sync;

    public RootMotionMode? RootMotion;
}
