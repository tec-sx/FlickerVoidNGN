namespace FlickerVoid.EngineLegacy.Animation.Compression;

/// <summary>How a compression preset keeps a clip's curves: every frame as recorded, or only the keys that hold them within the tolerance.</summary>
public enum CurveKeeping
{
    Keep,
    Reduce,
}
