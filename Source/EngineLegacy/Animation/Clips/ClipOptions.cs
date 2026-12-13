using FlickerVoid.EngineLegacy.Animation.Compression;

namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>How a clip is built: whether it loops, what its root motion does, its compression and what its file adds.</summary>
public sealed record ClipOptions
{
    public bool Loop { get; init; } = true;

    public RootMotionMode RootMotion { get; init; } = RootMotionMode.Mover;

    public CompressionSettings Compression { get; init; } = CompressionSettings.Body;

    /// <summary>The speed to use in place of the one measured from root motion, for clips made in place.</summary>
    public float? Speed { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public IReadOnlyList<ClipEvent> Events { get; init; } = [];

    public IReadOnlyList<ClipWarp> Warps { get; init; } = [];

    /// <summary>Curves from the clip's file, as keys, sampled at the clip's frames.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<CurveKey>> Curves { get; init; } = new Dictionary<string, IReadOnlyList<CurveKey>>();
}
