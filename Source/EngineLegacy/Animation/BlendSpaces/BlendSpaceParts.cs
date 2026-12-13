using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

/// <summary>What <see cref="BlendSpaceBuilder"/> makes a <see cref="BlendSpace"/> of.</summary>
internal sealed class BlendSpaceParts
{
    public required BlendSpaceAxis[] Axes { get; init; }

    /// <summary>The clips, each once for each rate it plays at.</summary>
    public required Clip[] Clips { get; init; }

    public required float[] ClipRates { get; init; }

    /// <summary>Each clip's phase markers in its seconds, rising, the last its first a length on; null where it has none.</summary>
    public required float[]?[] Markers { get; init; }

    public required int[] ExampleClips { get; init; }

    public required float[] Positions { get; init; }

    public required int[] Faces { get; init; }

    /// <summary>Each axis's range: its lowest value and how far it reaches.</summary>
    public required float[] Minimum { get; init; }

    public required float[] Extent { get; init; }

    /// <summary>The examples' lowest and highest places on each axis.</summary>
    public required float[] ExampleMinimum { get; init; }

    public required float[] ExampleMaximum { get; init; }

    /// <summary>Each axis's grid lines, from 0 at the range's lowest to 1 at its highest.</summary>
    public required float[][] Lines { get; init; }

    public required int[] GridExamples { get; init; }

    public required float[] GridWeights { get; init; }

    public BlendSpaceSync Sync { get; init; }

    public RootMotionMode? RootMotion { get; init; }
}
