namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>A named moment of a clip file, in seconds from its start, such as a foot touching the ground.</summary>
public sealed class ClipFileEvent
{
    public string Name { get; set; } = string.Empty;

    public float Time { get; set; }
}
