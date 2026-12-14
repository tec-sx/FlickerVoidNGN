namespace FlickerVoid.EngineLegacy.Animation.Compression;

/// <summary>
/// How closely a compressed clip follows its source: no joint's points (3 cm out from it, or as far as its farthest child
/// joint) may move further than the tolerance, which a joint's multiplier scales, such as 0.5 for the head.
/// </summary>
public sealed record CompressionSettings(string Name, float Tolerance)
{
    /// <summary>The default: one millimetre.</summary>
    public static CompressionSettings Body { get; } = new("Body", 0.001f);

    /// <summary>A quarter of a millimetre, for close shots of hands and faces.</summary>
    public static CompressionSettings Fine { get; } = new("Fine", 0.00025f);

    /// <summary>Four millimetres, for far crowds.</summary>
    public static CompressionSettings Crowd { get; } = new("Crowd", 0.004f);

    /// <summary>How far out from a joint, at the least, its points are measured, in metres.</summary>
    public float PointDistance { get; init; } = ClipCompressor.PointDistance;

    /// <summary>The largest turn a joint may be off by, in radians, tightening the tolerance of joints that reach far; 0 for none.</summary>
    public float Rotation { get; init; }

    /// <summary>The frames a second the clip is kept at; 0 keeps its source's.</summary>
    public int Rate { get; init; }

    /// <summary>Whether tracks that never leave the rest pose are folded away.</summary>
    public bool FoldRest { get; init; } = true;

    /// <summary>Whether tracks that never move are kept as one value.</summary>
    public bool KeepStill { get; init; } = true;

    /// <summary>Whether a curve keeps only the frames that hold it within <see cref="CurveTolerance"/>, rather than every frame.</summary>
    public bool ReduceCurves { get; init; }

    /// <summary>How far a reduced curve may stray from its source's value at any frame.</summary>
    public float CurveTolerance { get; init; } = 0.001f;

    /// <summary>Multipliers of the tolerance by joint name.</summary>
    public IReadOnlyDictionary<string, float> Joints { get; init; } = new Dictionary<string, float>(StringComparer.Ordinal);

    /// <summary>The preset of that name, or null.</summary>
    public static CompressionSettings? FindPreset(string name)
    {
        return name switch
        {
            "Body" => Body,
            "Fine" => Fine,
            "Crowd" => Crowd,
            _ => null,
        };
    }

    public float GetTolerance(string joint) => Tolerance * Joints.GetValueOrDefault(joint, 1);
}
